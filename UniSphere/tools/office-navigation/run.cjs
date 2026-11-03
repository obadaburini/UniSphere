const fs=require('node:fs'),path=require('node:path'),os=require('node:os'),{spawnSync}=require('node:child_process');
const root=path.resolve(__dirname,'../..'),temp=fs.mkdtempSync(path.join(os.tmpdir(),'unisphere-navigation-'));
const mode=process.argv.includes('--inspect')?'Inspect':'Checks';
fs.copyFileSync(path.join(__dirname,mode+'.cs.txt'),path.join(temp,'Program.cs'));
fs.writeFileSync(path.join(temp,'NavigationChecks.csproj'),`<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net8.0</TargetFramework><ImplicitUsings>enable</ImplicitUsings><Nullable>enable</Nullable></PropertyGroup><ItemGroup><FrameworkReference Include="Microsoft.AspNetCore.App"/><ProjectReference Include="${path.join(root,'UniSphere.csproj').replaceAll('&','&amp;')}"/></ItemGroup></Project>`);
const artifacts=path.join(temp,'artifacts'),cache=Object.keys(JSON.parse(fs.readFileSync(path.join(root,'obj/project.assets.json'),'utf8')).packageFolders)[0];
function run(args){const r=spawnSync('dotnet',args,{cwd:path.dirname(root),stdio:'inherit',windowsHide:true});if(r.status!==0)process.exit(r.status||1);}
run(['restore',path.join(temp,'NavigationChecks.csproj'),'--artifacts-path',artifacts,'--source',cache,'-p:NuGetAudit=false','--nologo']);
run(['build',path.join(temp,'NavigationChecks.csproj'),'--artifacts-path',artifacts,'--no-restore','--nologo']);
run([path.join(artifacts,'bin/NavigationChecks/debug/NavigationChecks.dll'),...process.argv.slice(2)]);
