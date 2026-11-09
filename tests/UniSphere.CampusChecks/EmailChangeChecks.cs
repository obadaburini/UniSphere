using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using UniSphere.Controllers;
using UniSphere.Data;
using UniSphere.Models;
using UniSphere.Services.Email;
using UniSphere.ViewModels.Account;

internal static class EmailChangeChecks
{
    public static async Task RunAsync(Func<AccountController> create, UserManager<ApplicationUser> users, ApplicationDbContext db, HttpContext http, Action<bool,string> check)
    {
        var suffix=Guid.NewGuid().ToString("N");
        var old="change-"+suffix+"@example.invalid";
        var target="new-"+suffix+"@example.invalid";
        var student=new ApplicationUser { UserName=old, Email=old, EmailConfirmed=true, FullName="Email change fixture", StudentId="change-"+suffix };
        const string password="InitialPass123!";
        check((await users.CreateAsync(student,password)).Succeeded,"Create isolated email-change student");
        await users.AddToRoleAsync(student,"Student");
        var original=http.User;
        var sender=new Sender();
        AccountController Controller(){ var c=create();c.Url=new OtpFixtureUrlHelper(c.ControllerContext);return c; }
        try {
            http.User=new ClaimsPrincipal(new ClaimsIdentity(new[]{new Claim(ClaimTypes.NameIdentifier,student.Id)},"fixture"));
            var wrong=Controller();
            check(await wrong.ChangeEmail(new(){NewEmail=target,CurrentPassword="wrong"},sender) is ViewResult && !wrong.ModelState.IsValid && sender.Count==0,"Wrong password cannot request an email change");
            var request=Controller();
            check(await request.ChangeEmail(new(){NewEmail=target,CurrentPassword=password},sender) is RedirectToActionResult {ActionName: "Profile"} && sender.Count==1 && sender.Recipient==target,"Email-change confirmation is sent to the new address");
            db.ChangeTracker.Clear();student=(await users.FindByIdAsync(student.Id))!;
            check(student.Email==old && student.EmailConfirmed,"Request leaves the confirmed original email active");
            check(await Controller().ChangeEmail(new(){NewEmail=target,CurrentPassword=password},sender) is ViewResult && sender.Count==1,"Repeated requests obey cooldown");
            var token=await users.GenerateChangeEmailTokenAsync(student,target);
            var bad=Controller();
            check(await bad.ConfirmEmailChange(new(){Email="tampered-"+target,Token=token},db) is ViewResult && !bad.ModelState.IsValid,"Email-change token rejects a modified target address");
            db.ChangeTracker.Clear();student=(await users.FindByIdAsync(student.Id))!;
            check(student.Email==old,"Invalid confirmation preserves original email");
            var expired=await users.GenerateChangeEmailTokenAsync(student,target);
            await users.UpdateSecurityStampAsync(student);
            var stale=Controller();
            check(await stale.ConfirmEmailChange(new(){Email=target,Token=expired},db) is ViewResult && !stale.ModelState.IsValid,"Security-stamp changes invalidate pending confirmation links");
            db.ChangeTracker.Clear();student=(await users.FindByIdAsync(student.Id))!;
            token=await users.GenerateChangeEmailTokenAsync(student,target);
            check(await Controller().ConfirmEmailChange(new(){Email=target,Token=token},db) is RedirectToActionResult {ActionName: "Profile"},"Valid confirmation changes the email");
            db.ChangeTracker.Clear();student=(await users.FindByIdAsync(student.Id))!;
            check(student.Email==target && student.UserName==target && student.EmailConfirmed,"Confirmation atomically updates email and email-based login");
            var replay=Controller();
            check(await replay.ConfirmEmailChange(new(){Email=target,Token=token},db) is ViewResult && !replay.ModelState.IsValid,"Used confirmation link is rejected");
            await users.AddToRoleAsync(student,"Admin");
            check(await Controller().ChangeEmail() is ForbidResult,"Student email editing cannot alter staff or mixed-role accounts");
        } finally {http.User=original;db.ChangeTracker.Clear();var cleanup=await users.FindByIdAsync(student.Id);if(cleanup!=null)await users.DeleteAsync(cleanup);}
    }
    private sealed class Sender : IEmailSender
    {
        public int Count; public string? Recipient;
        public Task<bool> SendAsync(string recipient,string subject,string html,string plainText,CancellationToken cancellationToken=default){Count++;Recipient=recipient;return Task.FromResult(true);}
    }
}
