# VORNE — World Generation

## Intent
A reproducible, geographically coherent flooded civilization, not random objects on a flat ocean. Natural islands are primary starts/resource sites; buildings emerge in compact drowned city districts; multiple distinct POI purposes, water travel and underwater expeditions. Maps can be configured by server owners. First-release development focus 1–3 km square; larger maps only after testing.

## WorldSpec and defaults
| Field | Proposed default/range, subject to validation |
|---|---|
| seed / generatorVersion | signed integer or stable hashed text; version pinned |
| mapSize | 1,000–3,000 m focus; configurable; reject unsafe values |
| islandCount/density | proportional to size; proposed 4–8 at 1 km, 8–16 at 2 km, 15–25 at 3 km |
| min/max island diameter | 40/1,200 m suggested absolute bounds; clamp to map and spacing |
| land/water ratio | water majority; proposal ~65–80% water, after geometric feasibility |
| ocean depth | configurable; shallow transit plus designated deeper routes |
| vegetation density | bounded configuration |
| POI density | large, small, underwater; constrained by available templates |
| urban cluster count/density | normalized, not scattered random skyscrapers |
| min water corridor | candidate 25–50 m, tune to boats and geography |
| spawn requirements | dry, accessible, enough starter resources, no POI conflicts |

Counts are proposed world placement counts, not counts of unique art templates or supported multiplayer capacity. Five island diameter classes from discussion: 40–80, 80–180, 180–400, 400–800, 800–1,200 m. For first release produce three art/terrain archetypes (small, medium, large), while diameter range stays configurable subject to validation. A 1 km map cannot contain an island larger than its available bounds. Distinguish natural island diameter (equivalent land area or bounding span, document which) from tall building footprint. Never promise all combinations feasible.

## Deterministic pipeline
1. Normalize and validate config, keep original desired values and effective values; reject impossible combinations with actionable reason rather than silently changing settings. Derive named PRNG streams from seed + generator version (terrain, islands, POI, resources, weather). Stable sort candidates; don't depend on HashSet order, Unity Random global state, frame timing or client float equality.
2. Generate candidate island centers using Poisson disk/variable-radius rejection sampling. Use Voronoi to define regional influence and optional ridges/regions, not as the sole coastline generator. Reserve shipping channels and start candidates. Weighted size distribution; pack large first, small fill gaps.
3. Build signed-distance land masks with warped noise (FBM/Simplex or equivalent), create natural coast shapes, smooth ridge/elevation curves, beaches/cliffs and seabed. Combine via max/union with separation checks. Sample deterministic heightmaps using quantized inputs or server manifest; connect terrain chunks at shared borders. Reject tiny fragments, flooded spawn sites, impossible steepness and accidental land bridges. Flatten POI footprints with blending and ensure navigable ramps.
4. Generate city cluster anchors separately from natural islands. Infer ruined road/bridge axes and building grid/offsets; reserve streets/water corridors and group architecture by coherent neighborhood. Use original modular prefabs with limited interior floors and safe stairs/ladders; blocked floors visibly sealed. Distant skyline via LOD; not all buildings interactable. Place large ships/structures in plausible maritime corridors, no accidental overlaps. Decorative geometry cannot block required routes.
5. Assign POI candidates with footprint, rotation, approach path, terrain depth/slope, dock/door access, water line, no-build radius, navmesh and loot profile. Prefer large landmark + small satellites; each has distinct loot/risks. Near start = basic resources, mid = advanced, deep = exclusive; avoid one uncontested route dominating everything. Include neutral trade site, underwater POIs and events anchors.
6. Place vegetation/resources with deterministic biome masks, exclusion zones, density and accessibility. Trees/ore physically reachable; match texture/ground color. Server generates stable spawn IDs and resource types. Separate decorative foliage from harvestable objects.
7. Validate and emit compact WorldManifest: world/config/version, deterministic placement IDs, terrain/chunk descriptors, POI transforms + templates/content versions, spawn/resource records, nav/route graph, protected zones, hash. Server authority supplies manifest (or validates matching generated data); client never decides spawn/loot/geometry authority by seed alone. Physics/collision consistent between server/client. Cache manifest and chunks; saves store mutations separately.
8. Preview from same manifest algorithm at low resolution, show map size/seed/shorelines/POIs/depth, warnings and effective settings. Create only after passing validation. Bounded attempts and timeout/cancel; on failure explain constraints and offer retry/new seed, not infinite loop.

## Validation matrix
- All islands in bounds, above sea plane where required, separated by usable channels; minimum area/slope for starts and building, no unreachable starts.
- Start has dry land, basic wood/stone/food/water acquisition route and achievable boat recipe. POI entrance/exit, no blocked doors or water-incompatible landing; reachable by required gear. No overlapping POI bounds, no submerged dry-room volumes.
- Water route graph connects major zones and dock sites for actual boat clearance; depth graph supports underwater entrances/exits and oxygen budget at corresponding gear tier. No infinite void within playable area. Boundary handling must be readable (proposed warning + server-authoritative restriction), never strand players.
- Adequate critical resources for configured population and safe trade approach. No new player must cross high-tier PvP choke to survive. No-build zones enforced server-side around POI/start/trade.
- Identical seed/config/generator version yields same canonical manifest hash across independent runs; if cross-platform numeric output differs, use serialized server data instead of client regeneration.
- Test fixed regression seeds (0, 1, -1, max input, formerly failing seeds), random batch of at least 100 valid configurations then sample larger batch as practical. Include min/max size and infeasible settings. Report runtime/memory/pass rate, log failure reason and save seed to reproduce; do not hide rejected maps.
- Every release template individually reviewed in Unity (geometry, collision, nav, entrances, loot sockets, underwater lighting) and visually inspect multiple seeds with screenshots. Verify client/server chunk alignment, streaming travel at boat speed, rejoin and world save.

## Content proposals
Main landmarks: partly submerged business tower (electronics), port/sunken wreck (marine components), industrial building (tools), possibly medical site (meds). Small POI examples: derelict pier, roadside ruin, rooftop service room, small wreck, island shed. Underwater: flooded shop, vehicle/warehouse wreck, industrial cellar. These are candidate combinations, not mandated unique counts. Target 3–4 major, 5–8 minor and 2–3 underwater unique template families; variations via layout/props/loot, not identical copy-paste skyline. Deep zones: shallow 0–10 m, medium 10–30 m, deep 30–60 m, future extreme 60–150 m (game abstraction, not real diving guidance). Choose actual depths and air timing by playtests; make high-tier dives rewarding but not mandatory for all playstyles.

## Streaming
Chunk geometry/height + static props asynchronously with bounded work per frame, pool repeatable visuals. Load distant silhouette LOD first, near colliders and interactables before entry; keep underwater/vertical transitions consistent. Server can retain logical chunks and load physics/AI as needed, while persisting all state; inactive bases continue authoritative decay via timers. Avoid popping, falling through terrain, or deleting objects when unloading client chunks. See OPTIMIZATION.md.
