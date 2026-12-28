using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using UniSphere.Data;
using UniSphere.Models.LostAndFound;
using UniSphere.Services.LostAndFound;
using UniSphere.Services.Storage;
using UniSphere.ViewModels.LostAndFound;

internal static class DuplicateCardChecks
{
    public static async Task RunAsync(DbContextOptions<ApplicationDbContext> options, ILostAndFoundImageStorage storage, byte[] png, int officeId, Action<bool,string> check)
    {
        await using var firstDb = new ApplicationDbContext(options);
        await using var secondDb = new ApplicationDbContext(options);
        var reader = new Reader(); var gated = new GatedStorage(storage);
        var first = new LostAndFoundWorkflow(firstDb, gated, reader);
        var second = new LostAndFoundWorkflow(secondDb, gated, reader);
        async Task<(LostAndFoundForm Form, LostAndFoundItem Item)> Stage(LostAndFoundWorkflow workflow, string user, string number)
        {
            reader.Number = number;
            var form = new LostAndFoundForm { IsUniversityCard = true, FoundLocation = "Duplicate test", SecurityOfficeId = officeId,
                Image = new FormFile(new MemoryStream(png), 0, png.Length, "Image", "card.png") { Headers = new HeaderDictionary(), ContentType = "image/png" } };
            var item = new LostAndFoundItem { UserId = user };
            check(await workflow.SaveAsync(form, item, true, default) == LostAndFoundWorkflow.ReviewRequired, "New card stages OCR review: " + number);
            form.Image = null; form.ConfirmOwner = true;
            return (form,item);
        }
        var a = await Stage(first, "reporter", "202288001");
        var b = await Stage(second, "other", "202288001");
        var firstSave = first.SaveAsync(a.Form, a.Item, true, default);
        await gated.FirstSave.Task.WaitAsync(TimeSpan.FromSeconds(10));
        var secondSave = second.SaveAsync(b.Form, b.Item, true, default);
        try
        {
            await Task.Delay(200);
            check(!secondSave.IsCompleted && gated.Saves == 1, "Concurrent confirmation waits before uploading while first writer holds card lock");
        }
        finally { gated.Release.TrySetResult(); }
        var results = await Task.WhenAll(firstSave, secondSave);
        check(results[0] == null && results[1] == LostAndFoundWorkflow.DuplicateCard && gated.Saves == 1, "Concurrent uploads save exactly one report and one image, returning duplicate message to second user");
        await using var verify = new ApplicationDbContext(options);
        check(await verify.LostAndFoundItems.CountAsync(x => x.CardOwnerUniversityNumber == "202288001") == 1, "Same card cannot be inserted twice by separate database contexts");
        var other = await Stage(second, "other", "202288002");
        check(await second.SaveAsync(other.Form, other.Item, true, default) == null, "Different card uploads normally even when image fixture bytes are identical");
        var correction = await Stage(second, "other", "202288003");
        correction.Form.CardOwnerUniversityNumber = "202288001";
        var before = gated.Saves;
        check(await second.SaveAsync(correction.Form, correction.Item, true, default) == LostAndFoundWorkflow.DuplicateCard && gated.Saves == before,
            "Correcting OCR to an existing card number is rejected before storage at final confirmation");
        correction.Form.CardOwnerUniversityNumber = "202288004";
        check(await second.SaveAsync(correction.Form, correction.Item, true, default) == null, "A valid unique corrected number can still be confirmed after duplicate validation");
        var winner = await firstDb.LostAndFoundItems.SingleAsync(x => x.Id == a.Item.Id);
        winner.Status = LostAndFoundStatus.Delivered; await firstDb.SaveChangesAsync();
        reader.Number = "202288001";
        var duplicateForm = new LostAndFoundForm { IsUniversityCard = true, FoundLocation = "Elsewhere", SecurityOfficeId = officeId,
            Image = new FormFile(new MemoryStream(png), 0, png.Length, "Image", "different-photo.png") { Headers = new HeaderDictionary(), ContentType = "image/png" } };
        check(await second.SaveAsync(duplicateForm, new() { UserId = "other" }, true, default) == LostAndFoundWorkflow.DuplicateCard,
            "Previously delivered card is still recognized as already uploaded, across users and filenames");
        var edit = new LostAndFoundForm { IsUniversityCard = true, FoundLocation = "Updated location", SecurityOfficeId = officeId, ConfirmOwner = true,
            CardOwnerName = winner.CardOwnerName, CardOwnerUniversityNumber = winner.CardOwnerUniversityNumber,
            CardOwnerMajor = winner.CardOwnerMajor, RowVersion = winner.RowVersion.ToArray() };
        check(await first.SaveAsync(edit, winner, false, default) == null, "Editing the existing card excludes its own report from duplicate check");
        var otherItem = await secondDb.LostAndFoundItems.SingleAsync(x => x.Id == other.Item.Id);
        edit.RowVersion = otherItem.RowVersion.ToArray(); before = gated.Saves;
        check(await second.SaveAsync(edit, otherItem, false, default) == LostAndFoundWorkflow.DuplicateCard && gated.Saves == before,
            "Changing another report to an existing owner number is rejected without replacing its image");
        check(await verify.LostAndFoundItems.AsNoTracking().AnyAsync(x => x.Id == otherItem.Id && x.CardOwnerUniversityNumber == "202288002"), "Rejected edit preserves the original card owner number");
        foreach (var item in await verify.LostAndFoundItems.Where(x => x.CardOwnerUniversityNumber!.StartsWith("202288")).ToListAsync())
        { verify.LostAndFoundItems.Remove(item); await storage.DeleteAsync(item.ImagePath); }
        await verify.SaveChangesAsync();
    }
    private sealed class Reader : IUniversityCardReader
    {
        public string Number { get; set; } = "202288001";
        public Task<UniversityCardReadResult> ReadAsync(byte[] image, string contentType, CancellationToken token) => Task.FromResult(new UniversityCardReadResult(true, "Fixture owner", Number, "Computing"));
    }
    private sealed class GatedStorage(ILostAndFoundImageStorage inner) : ILostAndFoundImageStorage
    {
        private int saves;
        public int Saves => saves;
        public TaskCompletionSource FirstSave { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public Task<ValidatedLostAndFoundImage> ValidateAsync(IFormFile file, CancellationToken token) => inner.ValidateAsync(file, token);
        public async Task<string> SaveAsync(ValidatedLostAndFoundImage image, bool isPrivate, CancellationToken token)
        {
            if (Interlocked.Increment(ref saves) == 1) { FirstSave.TrySetResult(); await Release.Task.WaitAsync(token); }
            return await inner.SaveAsync(image, isPrivate, token);
        }
        public Task<bool> TryDeleteAsync(string path) => inner.TryDeleteAsync(path);
        public Task DeleteAsync(string path) => inner.DeleteAsync(path);
        public Task<byte[]?> ReadPrivateAsync(string path, CancellationToken token) => inner.ReadPrivateAsync(path, token);
        public Task<byte[]?> ReadAsync(string path, CancellationToken token) => inner.ReadAsync(path, token);
        public Task<StoredImage?> OpenReadAsync(string path, bool privateOnly, string? ifNoneMatch, CancellationToken token) => inner.OpenReadAsync(path, privateOnly, ifNoneMatch, token);
    }
}
