// Reproduce the coordinate audit using Google's official decoder (not a production dependency).
// Download https://raw.githubusercontent.com/google/open-location-code/main/js/src/openlocationcode.js
// to artifacts/openlocationcode.js, or provide OLC_PATH. No network or database writes in this script.
const fs=require('node:fs'),path=require('node:path'),crypto=require('node:crypto'),assert=require('node:assert/strict');
const root=path.resolve(__dirname,'../..'),decoder=process.env.OLC_PATH||path.join(root,'artifacts/openlocationcode.js');
const hash=crypto.createHash('sha256').update(fs.readFileSync(decoder)).digest('hex');
assert.equal(hash,'271165812e3007d71b025b518cb2c0424a2646cb94cb5751521f3313d4b1e505','Audited official decoder SHA256');
const olc=require(decoder),source=fs.readFileSync(path.join(root,'UniSphere/Data/CampusPlaceSeeds.cs'),'utf8');
const anchor=[32.059026,36.155899];let count=0;
for(const m of source.matchAll(/new\("([^"]+)", "([^"]+)", "([^"]+)", "([^"]+)", "([^"]+)", ([\d.]+), ([\d.]+)\)/g)){
 const full=olc.recoverNearest(m[5].slice(4),...anchor),area=olc.decode(full);
 assert.equal(full,m[5]);assert.ok(Math.abs(area.latitudeCenter-Number(m[6]))<1e-10&&Math.abs(area.longitudeCenter-Number(m[7]))<1e-10);
 // Independent short-code recovery using a Zarqa city reference in the same local cell.
 assert.equal(olc.recoverNearest(m[5].slice(4),32.06,36.09),full);
 assert.ok(Number(m[6])>=32.057&&Number(m[6])<=32.062&&Number(m[7])>=36.151&&Number(m[7])<=36.159);
 console.log(m[2]+' | '+full+' | '+m[6]+', '+m[7]);count++;
}
assert.equal(count,15);
const outlier=olc.decode(olc.recoverNearest('3379+233',...anchor));
assert.ok(Math.abs(outlier.longitudeCenter-36.067671875)<1e-10);
console.log('Excluded outlier: 8G4R3379+233 | '+outlier.latitudeCenter+', '+outlier.longitudeCenter);
console.log('15 place mappings and 1 excluded outlier reproduced using the official decoder.');
