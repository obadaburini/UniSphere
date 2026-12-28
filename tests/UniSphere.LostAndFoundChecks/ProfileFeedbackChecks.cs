using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using UniSphere.Data;
using UniSphere.Models;
using UniSphere.Services.LostAndFound;

internal static class ProfileFeedbackChecks
{
    public static async Task RunAsync(ApplicationDbContext db, IServiceProvider services, Uri address, byte[] png, FixtureBlobStorage blobs, Action<bool,string> check)
    {
        var cookies = new CookieContainer();
        using var client = new HttpClient(new HttpClientHandler { AllowAutoRedirect=false, CookieContainer=cookies }) { BaseAddress=address };
        client.DefaultRequestHeaders.Add("X-Fixture-Role","Student"); client.DefaultRequestHeaders.Add("X-Fixture-User","reporter");
        client.DefaultRequestHeaders.Add("X-UniSphere-Profile","1");
        string Token(string html) => WebUtility.HtmlDecode(Regex.Match(Regex.Match(html,"<input[^>]*name=\"__RequestVerificationToken\"[^>]*>").Value,"value=\"([^\"]*)\"").Groups[1].Value);
        async Task<string> Page() => await client.GetStringAsync("/Account/Profile");
        async Task<HttpResponseMessage> Save(byte[]? bytes=null, string file="photo.png", string mime="image/png", bool remove=false, bool csrf=true, bool spoof=false)
        {
            var html=await Page();var data=new MultipartFormDataContent();
            data.Add(new StringContent("Profile Check Student"),"FullName");
            data.Add(new StringContent(remove.ToString()),"RemoveProfilePhoto");
            if(csrf)data.Add(new StringContent(Token(html)),"__RequestVerificationToken");
            if(spoof){data.Add(new StringContent("other"),"userId");data.Add(new StringContent("other"),"Id");data.Add(new StringContent("blob/private/forged.jpg"),"ProfileImagePath");}
            if(bytes!=null){var image=new ByteArrayContent(bytes);image.Headers.ContentType=new MediaTypeHeaderValue(mime);data.Add(image,"ProfilePhoto",file);}
            using(data)return await client.PostAsync("/Account/Profile",data);
        }
        async Task<string?> Stored(){db.ChangeTracker.Clear();return await db.Users.Where(u=>u.Id=="reporter").Select(u=>u.ProfileImagePath).SingleAsync();}
        async Task<bool> Saved(HttpResponseMessage response){using var json=JsonDocument.Parse(await response.Content.ReadAsStringAsync());return json.RootElement.GetProperty("saved").GetBoolean();}
        check((await Page()).Contains("name=\"ProfilePhoto\"") && (await Stored())==null,"Profile supports upload while preserving initials for existing users");
        using(var response=await Save(png,csrf:false))check(response.StatusCode==HttpStatusCode.BadRequest,"Profile upload requires antiforgery");
        foreach(var invalid in new[]{(Bytes:png,Name:"photo.exe",Mime:"image/png"),(Bytes:"<svg onload='bad()'/>"u8.ToArray(),Name:"photo.png",Mime:"image/png"),(Bytes:new byte[5*1024*1024+1],Name:"large.png",Mime:"image/png")})
            using(var response=await Save(invalid.Bytes,invalid.Name,invalid.Mime))check(!await Saved(response),"Invalid/oversized profile image rejected: "+invalid.Name);
        check(await Stored()==null,"Rejected uploads do not change stored avatar");
        using(var response=await Save(png,spoof:true))check(await Saved(response),"Valid PNG profile upload succeeds");
        var first=(await Stored())!;
        check(Regex.IsMatch(first,@"\Ablob/private/[a-f0-9]{32}\.jpg\z"),"Profile image uses a random private storage key");
        check(await db.Users.Where(u=>u.Id=="other").Select(u=>u.ProfileImagePath).SingleAsync()==null,"Forged user IDs and paths cannot modify another account");
        using(var response=await client.GetAsync("/Account/ProfilePhoto")){
            check(response.StatusCode==HttpStatusCode.OK&&response.Content.Headers.ContentType?.MediaType=="image/jpeg","Profile image endpoint streams normalized JPEG");
            check(response.Headers.CacheControl?.NoStore==true,"Profile image is never publicly cached");
            using var image=SixLabors.ImageSharp.Image.Load(await response.Content.ReadAsByteArrayAsync());
            check(image.Width==512&&image.Height==512&&image.Metadata.ExifProfile==null,"Profile image is bounded to 512px with metadata stripped");
        }
        using(var other=new HttpClient(new HttpClientHandler{AllowAutoRedirect=false}){BaseAddress=address}){
            other.DefaultRequestHeaders.Add("X-Fixture-Role","Student");other.DefaultRequestHeaders.Add("X-Fixture-User","other");
            using var denied=await other.GetAsync("/Account/ProfilePhoto?userId=reporter");check(denied.StatusCode==HttpStatusCode.NotFound,"Another account cannot read the uploaded profile image by supplying a user ID");
        }
        using(var response=await Save(png))check(await Saved(response),"Replacing the profile image succeeds");
        var second=(await Stored())!;check(first!=second,"Replacement gets a new storage key");
        await services.GetRequiredService<ImageCleanup>().DrainAsync();
        check(await blobs.ReadAsync(first,CancellationToken.None)==null&&await blobs.ReadAsync(second,CancellationToken.None)!=null,"Cleanup removes the old photo and retains the current photo");
        var manager=services.GetRequiredService<UserManager<ApplicationUser>>();
        var roleManager=services.GetRequiredService<RoleManager<IdentityRole>>();if(!await roleManager.RoleExistsAsync("Student"))await roleManager.CreateAsync(new("Student"));
        var user=(await manager.FindByIdAsync("reporter"))!;user.StudentId="202301183";user.EmailConfirmed=true;await manager.UpdateAsync(user);
        if(!await manager.HasPasswordAsync(user))await manager.AddPasswordAsync(user,"ProfileCheck!247");
        if(!await manager.IsInRoleAsync(user,"Student"))await manager.AddToRoleAsync(user,"Student");
        using(var session=new HttpClient(new HttpClientHandler{AllowAutoRedirect=false,CookieContainer=new()}){BaseAddress=address}){
            async Task Login(){var html=await session.GetStringAsync("/Account/Login");using var response=await session.PostAsync("/Account/Login",new FormUrlEncodedContent(new Dictionary<string,string>{{"Identifier","202301183"},{"Password","ProfileCheck!247"},{"__RequestVerificationToken",Token(html)}}));check(response.StatusCode==HttpStatusCode.Redirect,"Real account login succeeds in the disposable test database");}
            await Login();var profile=await session.GetStringAsync("/Account/Profile");check(profile.Contains("data-profile-photo")&&profile.Contains(Path.GetFileNameWithoutExtension(second)),"Saved profile image persists in a real cookie-authenticated session");
            using(var logout=await session.PostAsync("/Account/Logout",new FormUrlEncodedContent(new Dictionary<string,string>{{"__RequestVerificationToken",Token(profile)}})))check(logout.StatusCode==HttpStatusCode.Redirect,"Real logout completes without changing the image");
            using(var anonymous=await session.GetAsync("/Account/ProfilePhoto"))check(anonymous.StatusCode!=HttpStatusCode.OK,"Profile image access is denied after logout");
            await Login();check((await session.GetStringAsync("/Account/Profile")).Contains(Path.GetFileNameWithoutExtension(second)),"Profile image survives logout and login");
        }
        using(var response=await Save(remove:true))check(await Saved(response),"Removing the profile image succeeds");
        check(await Stored()==null,"Removed profile image is unlinked from the user");
        await services.GetRequiredService<ImageCleanup>().DrainAsync();check(await blobs.ReadAsync(second,CancellationToken.None)==null,"Deleted profile image is cleaned safely");
        check(!(await Page()).Contains("data-profile-photo"),"Initials return after profile photo removal");
        Console.WriteLine("Profile photo integration checks completed; no application database was modified.");
    }
}
