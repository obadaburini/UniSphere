# Saved walking-network diagnosis

Read-only inspection of the configured development database on 2026-09-25, before changing path creation. No fixtures or application seeding were run against this database.

- Active nodes: **99**
- Active edges: **56** (all endpoints active)
- Connected components: **43**
- Isolated active nodes: **12, 107, 108**
- Geometric interior crossings without shared endpoints: **13 edge pairs**

Crossing edge IDs: `7/20`, `9/13`, `9/43`, `12/19`, `18/19`, `19/36`, `19/37`, `21/22`, `21/24`, `24/25`, `25/53`, `32/40`, `43/44`.

The old editor reused nodes only within 3 meters of an endpoint. It did not split edges at crossings or snap endpoints onto edge interiors. Visual crossings therefore do not necessarily create graph adjacency. Dijkstra correctly rejects routes between different components. Geographic crossings are based on the stored 2D segments; the data has no elevation or bridge information.

## Components

Each row is a separate disconnected component, including singleton nodes.

| Component | Active node IDs |
|---|---|
| 1 | 10, 11 |
| 2 | 12 |
| 3 | 13, 14, 15, 18, 19 |
| 4 | 16, 17, 74 |
| 5 | 20, 21 |
| 6 | 22, 23 |
| 7 | 24, 25 |
| 8 | 26, 27 |
| 9 | 28, 29, 34, 35 |
| 10 | 30, 31 |
| 11 | 32, 33, 62, 63 |
| 12 | 36, 37 |
| 13 | 38, 39 |
| 14 | 40, 41 |
| 15 | 42, 43 |
| 16 | 44, 45 |
| 17 | 46, 47 |
| 18 | 48, 49 |
| 19 | 50, 51, 55 |
| 20 | 52, 53, 54 |
| 21 | 56, 57 |
| 22 | 58, 59 |
| 23 | 60, 61 |
| 24 | 64, 65 |
| 25 | 66, 67 |
| 26 | 68, 69 |
| 27 | 70, 71 |
| 28 | 72, 73 |
| 29 | 75, 76 |
| 30 | 77, 78 |
| 31 | 79, 80 |
| 32 | 81, 82 |
| 33 | 83, 84 |
| 34 | 85, 86 |
| 35 | 87, 88, 89, 90, 91 |
| 36 | 92, 93 |
| 37 | 94, 95 |
| 38 | 96, 97 |
| 39 | 98, 99, 100, 101 |
| 40 | 102, 103 |
| 41 | 104, 105, 106 |
| 42 | 107 |
| 43 | 108 |

## Reproduce

Read-only current-data inspection (prints coordinates and edges as well as components):

```powershell
dotnet run -c Release --project tests/UniSphere.CampusPathChecks -- --inspect-network
```

Write tests only against a disposable database:

```powershell
dotnet run -c Release --project tests/UniSphere.CampusPathChecks -- --isolated-localdb
```

The Admin validation endpoint is read-only. New path saves join intersections along the drawn path, soft-deactivate replaced edges, and save geographically measured replacement segments in one transaction. Existing disconnected components are not globally repaired or bridged automatically.
