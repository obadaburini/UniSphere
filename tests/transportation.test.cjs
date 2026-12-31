const assert = require("node:assert/strict");
const busPath = require("../UniSphere/wwwroot/js/transportation.js");
const { routes } = require("../UniSphere/wwwroot/data/bus-roads.json");

assert.equal(Object.keys(routes).length, 8);
for (const key of Object.keys(routes)) {
    const nodes = JSON.parse(key).map(([lat, lng]) => ({ lat, lng }));
    assert.deepEqual(nodes.at(-1), { lat: 32.060535265966244, lng: 36.15450793529995 });
    for (const returning of [false, true]) {
        const { stops, line, approximate } = busPath(nodes, routes, returning);
        assert.equal(approximate, false);
        assert.equal(stops.length, 3);
        assert.equal(stops[0], nodes[returning ? 2 : 0]);
        assert.equal(stops[2], nodes[returning ? 0 : 2]);
        assert.deepEqual(line[0], [stops[0].lat, stops[0].lng]);
        assert.deepEqual(line.at(-1), [stops[2].lat, stops[2].lng]);
        assert.ok(line.length > 100);
        assert.ok(line.some(([lat,lng]) => lat === nodes[1].lat && lng === nodes[1].lng));
        for (const index of [0,1,2]) {
            const changed = structuredClone(nodes);
            changed[index].lat += 0.001;
            assert.equal(busPath(changed, routes, returning).approximate, true);
        }
        assert.equal(busPath(nodes, {}, returning).line.length, 3);
        assert.equal(busPath([nodes[0], nodes[2]], routes, returning).approximate, true);
    }
}
console.log("PASS eight cached road routes in both directions, waypoint order and invalidation");

const { routeMatches, nextDeparture } = busPath;
const route = { id: 8, search: "سَحاب Sahab", area: "Amman", days: "SundayTuesdayThursday", trips: [
    { status: "Cancelled", departure: "06:00" },
    { status: "Scheduled", departure: "07:10" }
] };
assert.equal(routeMatches(route, "سحاب", "Amman", true, new Set([8])), true);
assert.equal(routeMatches(route, "SAHAB", "", false, new Set()), true);
assert.equal(routeMatches(route, "SAHAB", "Zarqa", false, new Set([8])), false);
assert.equal(routeMatches(route, "SAHAB", "", true, new Set()), false);
assert.equal(nextDeparture([route], 0, "06:00", false).time, "07:10");
assert.equal(nextDeparture([route], 0, "08:00", false).offset, 2);
assert.equal(nextDeparture([route], 0, "08:00", true), null);
assert.equal(nextDeparture([route], 5, "08:00", false).offset, 2);
console.log("PASS bilingual route search, region and favorites filters, operating days and next departure");

assert.equal(nextDeparture([{...route, trips:[{status:"Scheduled",returning:true,departure:"16:15"}]}], 0, "08:00", true).time, "16:15");

const { closestPoint } = busPath;
const points = [{lat:null,lng:null},{lat:31,lng:35},{lat:32,lng:36}];
assert.equal(closestPoint(points,32.01,36).point, points[2]);
assert.ok(Math.abs(closestPoint(points,32.01,36).distance - 1112) < 1);
assert.equal(closestPoint([],32,36),null);
assert.equal(closestPoint([{lat:100,lng:36}],32,36),null);
console.log("PASS nearest saved point, geographic distance and missing coordinates");
