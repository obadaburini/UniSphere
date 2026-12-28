// Creates a temporary test project; does not alter application startup, roles, or any existing database.
const fs = require('node:fs'), os = require('node:os'), path = require('node:path');
const { spawnSync } = require('node:child_process');
const root = path.resolve(__dirname, '../..');
const temp = fs.mkdtempSync(path.join(os.tmpdir(), 'unisphere-offices-'));
fs.copyFileSync(path.join(__dirname, 'Checks.cs.txt'), path.join(temp, 'Program.cs'));
const escaped = path.join(root, 'UniSphere.csproj').replaceAll('&', '&amp;');
fs.writeFileSync(path.join(temp, 'OfficeChecks.csproj'), `<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net8.0</TargetFramework><ImplicitUsings>enable</ImplicitUsings><Nullable>enable</Nullable></PropertyGroup><ItemGroup><FrameworkReference Include="Microsoft.AspNetCore.App"/><ProjectReference Include="${escaped}"/></ItemGroup></Project>`);
const artifacts = path.join(temp, 'artifacts');
const cache = Object.keys(JSON.parse(fs.readFileSync(path.join(root, 'obj/project.assets.json'), 'utf8')).packageFolders)[0];
function run(args) {
    const result = spawnSync('dotnet', args, { cwd:path.dirname(root), stdio:'inherit', windowsHide:true });
    if (result.status !== 0) process.exit(result.status || 1);
}
run(['restore',path.join(temp,'OfficeChecks.csproj'),'--artifacts-path',artifacts,'--source',cache,'-p:NuGetAudit=false','--nologo']);
run(['build',path.join(temp,'OfficeChecks.csproj'),'--artifacts-path',artifacts,'--no-restore','--nologo']);
run([path.join(artifacts,'bin/OfficeChecks/debug/OfficeChecks.dll')]);
