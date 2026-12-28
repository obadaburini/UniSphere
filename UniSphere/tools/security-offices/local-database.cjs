const fs = require('node:fs'), os = require('node:os'), path = require('node:path');
const { spawnSync } = require('node:child_process');
const root = path.resolve(__dirname, '../..');
const temp = fs.mkdtempSync(path.join(os.tmpdir(), 'unisphere-office-local-'));
fs.copyFileSync(path.join(__dirname, 'LocalDatabase.cs.txt'), path.join(temp, 'Program.cs'));
fs.writeFileSync(path.join(temp, 'LocalDatabase.csproj'), `<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net8.0</TargetFramework><ImplicitUsings>enable</ImplicitUsings><Nullable>enable</Nullable></PropertyGroup><ItemGroup><FrameworkReference Include="Microsoft.AspNetCore.App"/><ProjectReference Include="${path.join(root,'UniSphere.csproj').replaceAll('&','&amp;')}"/></ItemGroup></Project>`);
const artifacts=path.join(temp,'artifacts');
const cache=Object.keys(JSON.parse(fs.readFileSync(path.join(root,'obj/project.assets.json'),'utf8')).packageFolders)[0];
function run(args) { const r=spawnSync('dotnet',args,{cwd:path.dirname(root),stdio:'inherit',windowsHide:true}); if(r.status!==0)process.exit(r.status||1); }
run(['restore',path.join(temp,'LocalDatabase.csproj'),'--artifacts-path',artifacts,'--source',cache,'-p:NuGetAudit=false','--nologo']);
run(['build',path.join(temp,'LocalDatabase.csproj'),'--artifacts-path',artifacts,'--no-restore','--nologo']);
run([path.join(artifacts,'bin/LocalDatabase/debug/LocalDatabase.dll'),...process.argv.slice(2)]);
