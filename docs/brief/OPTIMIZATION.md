# VORNE — Optimization and performance

## Philosophy
HDRP and art quality are essential, but frame rate must also improve through architecture, content budgets, physics, networking, data and streaming. Measure before optimizing; don't make low settings the only solution. Both developers' actual machines are the first target; inventory specs, OS, driver, VRAM/RAM, disk, editor version, resolution and power settings. RTX 2060-class discussed previously, second PC unknown; do not claim official requirements before tests.

## Provisional target ladder (1080p)
| Preset | Reference GPU | Target |
|---|---|---|
| Low | GTX 1660 | 60 fps |
| Medium | RTX 2060 | 60 fps |
| High | RTX 3060 | 60 fps |
| Ultra | RTX 4070 | 60+ fps |
These prior proposed targets are not measured; revise published requirements based on evidence, not silently lower artistic/functional requirements. 60 fps = 16.67 ms frame budget; CPU/GPU overlap so measure each, not sum arbitrarily. Provisional p99 frame target <= 33 ms and no recurring long hitch; report 1% lows, not just averages. No mandatory ray tracing. Include upscaling only if supported, clear quality controls and tested PvP fairness.

## Measurement protocol
Unity Profiler, Memory Profiler, Frame Debugger; use build profiling rather than only Editor; record frame timing, CPU main/render thread, GPU, draw/dispatch calls and batches, VRAM/RAM, garbage allocation/GC, loading time, shader stutter, disk/save duration, server tick time and memory, network bandwidth/ping/loss/packet count. Capture 60–120 seconds fixed route per preset, repeat 3 runs after warmup and include cold startup. Two clients + dedicated server; baseline and stress (many structures, boats, NPC, event, loot), boat streaming, underwater, city rooftop, night storm. Log machine and settings, seed/config, commit, player count, timestamps; compare before/after same scenario. Run longer 30–60 minute playing test and server soak 4+ hours where practical; no leaks trend. Use logs and captures to justify changes, not fake numbers.

## Work budget checklist
- **GPU:** LODGroups with tuned transitions, instanced/static batching as appropriate, SRP-compatible shaders, texture atlases/trim, occlusion (evaluate for open water vs dense interiors), frustum/distance culling, shadow distance/resolution scaling. Budget water reflections/refraction, transparency/overdraw, volumetrics and particles; ocean LOD/camera-relative render. Stable low settings maintain cover/collision.
- **CPU:** remove per-frame global searches and avoid expensive allocation; event-driven inventory/UI, batch/limit spawn, asynchronous chunk generation/loading with cancellation; jobs/Burst only measured hot paths, deterministic output. Limit per-frame initialization, cache expensive queries.
- **Memory/VRAM:** texture import compression/platform formats, mip streaming, appropriate sizes (2K selectively, 4K only justified), unload unused addressable/prefab references without thrashing, pools bounded by use, no duplicate material instances. Track resident memory after repeated chunk cycles and scene changes.
- **Physics:** simple convex/static collision, layers and query filters, server simulation only for relevant moving objects; static building foundations (land and sea), avoid per-piece rigidbody. Boat collision/seat handling deterministic enough for authority; don't simulate visual waves across network.
- **AI:** server-only active guards, budgeted perception/path requests, stagger updates, inactive chunks logical state, pooling and safe despawn; ensure AI works on walkable authored surfaces.
- **Network:** spatial interest sets, relevance per client, send rates/quantization/deltas, reliable transactions separately, rate limits, no replication of decoration. Check packet loss recovery and state consistency. No false promises on concurrency; benchmark max tested players.
- **Server:** headless without visual/audio systems, clock/tick metrics, chunk activation and persistence. 20–30 Hz provisional simulation; p95 tick under interval with headroom, log overrun. CPU/memory growth and disk stalls matter more than client FPS.
- **Disk/build:** separate client/headless content, avoid unused imported megapacks; async load/prefetch at boat transit speed, compression appropriate, version saves, bound log/journal size, backups/retention. Validate integrity before deletion.
- **Shader/first-load:** prewarm needed variants only if measurement justifies; no universal variant explosion. Avoid pink materials after stripping; compare build lighting across presets.
- **Multiplayer fairness:** Low doesn't remove important cover/visual obstruction; server rules don't depend on graphical settings; verify fog/visibility differences and draw-distance abuse.

## Performance acceptance
Report actual minimum/recommended configs and max tested players, including weakest PC, after test. FPS floor and memory budgets agreed by humans if targets missed. No recurring crash, severe streaming hole, memory leak, server tick collapse or unbounded queue at declared target. Use profiling to determine constraints; if needed reduce content density or map scope by owner approval rather than changing mechanics. Keep benchmark scenes/routes and historical CSV/logs with build IDs in approved repository; do not commit large binary captures unless approved.
