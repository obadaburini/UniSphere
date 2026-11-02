// Validate real compiled Razor artifacts after the existing --ui-render check.
const fs=require('node:fs'),path=require('node:path'),os=require('node:os'),assert=require('node:assert/strict');
const root=path.resolve(__dirname,'../..'),renders=path.join(os.tmpdir(),'unisphere-ui-render');
let count=0; const check=(value,label)=>{assert.ok(value,label);count++;};
for(const culture of ['en','ar']) for(const page of ['Login','Register']) {
    const html=fs.readFileSync(path.join(renders,`${culture}-Anonymous-Account-${page}.html`),'utf8');
    const main=html.match(/<main\b[^>]*>([\s\S]*?)<\/main>/)[1];
    let depth=0;
    for(const match of main.replace(/<script\b[^>]*>[\s\S]*?<\/script>/g,'').matchAll(/<\/?div\b[^>]*>/g)) { depth+=match[0].startsWith('</')?-1:1;check(depth>=0,'Authentication wrapper never closes its parent: '+page+'/'+culture); }
    check(depth===0,'Authentication div wrappers balance: '+page+'/'+culture);
    check(!main.includes('auth-visual'),'No split-screen decorative panel');
    check(html.includes('auth-photo-workspace'),'Full-page backdrop stays scoped to authentication');
    check((main.match(/<form\b/g)||[]).length===1 && main.includes('name="__RequestVerificationToken"'),'One secure auth form');
    for(const input of page==='Login'?['Identifier','Password']:['FullName','StudentId','Email','Password','ConfirmPassword']) check(main.includes(`name="${input}"`),'Preserve auth field: '+input);
    check(main.includes('data-password-toggle="Password"') && !html.includes('site-header'),'Standalone authentication and visibility control retained');
    check(html.includes(`dir="${culture==='ar'?'rtl':'ltr'}"`) && html.includes('auth-background.css'),'Direction and scoped CSS retained');
    check(!html.includes('????'),'No broken translations');
}
const recovery=fs.readFileSync(path.join(renders,'en-Anonymous-Account-ForgotPassword.html'),'utf8');
check(!recovery.includes('auth-visual') && !recovery.includes('auth-background.css'),'Recovery pages retain their existing compact design');
const css=fs.readFileSync(path.join(root,'wwwroot/css/auth-background.css'),'utf8');
check(!/position\s*:\s*fixed|100vw|background-attachment|animation\s*:|min-height\s*:/.test(css),'No fixed/parallax/viewport overflow or forced height on decorative image');
check(fs.existsSync(path.join(root,'wwwroot/images/auth/campus-background.png')),'Background asset exists');
console.log(`${count} compiled auth markup, form, localization and background containment checks passed. Visual viewport measurements require a browser.`);
