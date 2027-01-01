# VORNE — Technical Design

## 1. Decisions to validate before coding
Use a mutually supported Unity LTS release with HDRP, pin editor and package versions in ProjectVersion.txt and packages-lock.json; verify official Unity documentation (https://docs.unity3d.com/) for the chosen version, not assumptions from another version. Verify Blender version and compatible export pipeline. Decide network library after checking dedicated/headless build, server authority, interest management, transport, license, costs, NAT options, and two-machine test. Candidates: Netcode for GameObjects with compatible transport or an established maintained alternative; do not combine frameworks. Do not select any package requiring mandatory paid backend. These are engineering proposals, not frozen game mechanics. Record decisions and measured results in repo after authorization.

## 2. Boundaries
Suggested Unity folder structure (one owner per module, preserve .meta):
Assets/Vorne/{Core,Content,World,Networking,Player,Combat,Inventory,Crafting,Building,Boats,Diving,AI,Events,Economy,UI,Audio,Art,Tests}; separate Editor tooling, scenes, client/server build profiles and asmdef per meaningful boundary. Shared plain C# domain rules where feasible, adapters for Unity and networking. Data definitions via ScriptableObjects or equivalent versioned registry; state via serializable records, not scene object references. No hard dependency from domain to presentation.

| Module | Contract / responsibility |
|---|---|
| Core | IDs, clocks, config, results, schema versions |
| World | WorldSpec -> validated WorldManifest -> chunk descriptors |
| Networking | authentication/session, command validation, snapshots/deltas, connection lifecycle |
| Player | movement, survival, respawn, equipment state |
| Combat | WeaponDef, ShotIntent, damage outcome, durability |
| Inventory | transactional containers, item instances and stacks |
| Crafting | RecipeDef, progression, server clock, resource debit |
| Building | validated placement, supports, ownership, decay, upgrades, damage |
| Boats | server transform/control, seats, fuel, cargo, docking |
| Diving | submerged state, oxygen, gear, loot eligibility |
| AI/Event/Economy | spawn/state, contextual loot, events, safe zone and trading |
| Presentation | input, HUD, models, audio, particles, camera, interpolation |
| Persistence | save journal/checkpoints/recovery/migration and backup |

## 3. Multiplayer
Run one simulation for local listen-host and headless dedicated server. Server owns world/characters, inventory, ownership, resource state, trades, craft, health, deaths, boats, base damage, loot tables, timings, NPCs and events. Client sends sequenced intent; validate authenticated player, ownership, state, range, line of sight where relevant, rate/cooldown, available materials, config, payload bounds and replay. Use reliable ordered messages for critical inventory/placement/state changes; snapshots/deltas for transforms as appropriate. Reject malformed, duplicated or stale commands; do not trust client position/time/damage/price. Predict local motion/shot presentation when needed; reconcile; remote interpolation; capped lag compensation only after measurement, not client-reported hits. Recommended initial simulation tick and snapshot rates are tuning variables (e.g. 20–30 Hz simulation, 10–20 Hz snapshots), not promised. Measure on two real clients with latency/loss.

Interest management via spatial cells and relevance sets including boats, high buildings and underwater objects; always include essential own team/nearby data within reason; avoid broadcasting all inventories, secret loot and distant entities. Batch, quantize and delta where measured helpful. Server-side AI only. Don't replicate purely visual wave meshes, foliage, particle systems or audio. Send weather state and synchronized time. No gameplay physics driven by client shaders.

Player-host can also be server admin: no claim of fair competitive trust on untrusted hosts; don't claim anti-cheat guarantees. Validate version/content hash before joining; reject incompatible saves/protocols cleanly. Avoid sending unneeded private state; limit chat/name length, rate and unsafe markup. Establish stable local/player identity and reconnect token mechanism; do not imply identity provider is free or available. Duplicate login handling, bans, role checks and admin commands must be server-side. Passwords never stored plaintext in client logs; prefer established transport/auth primitives and secure password verification. Do not invent crypto.

## 4. Hosting and discovery
Offer local world creation (listen server), standalone server executable without renderer, documented command-line/config, local/LAN and direct IP/port connection, public/private indication + password. Browser lists reachable servers from a validated discovery approach. Assess LAN broadcast, user-supplied directory/community registry or available free service: no central cost assumption, no fictitious listings. If WAN discovery requires infrastructure, expose truthful limitation and escalate; direct IP is a fallback, not a substitute for an unimplemented mandatory browser. For NAT/CGNAT/firewall document that incoming connections may need port forwarding, accessible IPv4/IPv6 or a permitted relay/VPN; no guarantee every home network can host publicly. Test independent networks and avoid opening ports automatically without owner permission. Never advertise admin passwords, private IP or endpoints not consented for listing. Stop server gracefully, flush saves; offline world unavailable and no unattended raids when process is off.

Example configuration contract (values provisional):
serverName, isPublic, bindAddress, port, passwordVerifier, maxPlayers, teamLimit, worldSpec, wipeMode, gatherMultiplier, lootMultiplier, craftSpeedMultiplier, upkeepMultiplier, saveInterval, schemaVersion. Manual wipe requires explicit admin confirmation and backup. Config ranges/validation; avoid invalid density/negative multipliers. Future schedule/partial wipe policies use same versioned schema. Offline raid rule fixed as approved; no silent feature toggles.

## 5. Data and persistence
Stable IDs: WorldId, PlayerId, EntityId, ItemDefId, ItemInstanceId, ContainerId, RecipeId, BuildingPieceId, BoatId, PoiId, EventId. Distinguish item definition from instance (quantity, current/max durability, attachments, ownership). Use deterministic definition manifest hash and explicit migrations. Stable ID for generated entities from world/generator version + chunk + placement ID; dynamic entities use server IDs. Never reuse IDs within a world.

Atomic domain operations: validate complete transaction -> calculate -> commit once -> replicate -> persist/journal. Commands have request IDs, deduplicate/reject replay. Crafting debits once; trade reserves capacity and money before mutation; loot/death transfer items once; disconnect not duplicate; repair changes max durability. Resource respawn has server timers and occupancy checks. Structures use snap grid/graph, supports and owner authorization; server validates no-build zones, material upgrades, decay and blast damage using game parameters. Do not implement real-world construction of explosives.

Save WorldManifest, generator version/seed/config, game time, chunk state/deltas, structures/ownership/upkeep, player state/blueprints/respawn, containers, boats, resource/loot timers, NPC/event relevant state and teams. Use bounded schema-versioned serialization with validated size/IDs; choose file-based snapshots + journal or embedded database based on atomicity and measured size. Write temp -> flush -> atomically replace; rolling backup; recover last valid save if corruption, no automatic wipe on load error. Explicit migration, rollback procedure and isolated test copies. Manual wipe creates new WorldId and backs up old. Timers use server clock, documented downtime policy. Because offline raid only while running, propose simulation-time timers by default; confirm decay behavior for downtime with owners before changing it.

## 6. Core implementation detail and edge conditions
- Movement: capsule/controller, input intent, grounded/swim/submerged transitions with hysteresis; robust climbing and boat seating; authoritative checks against movement exploits. Respawn defined in validated start zone or authorized bed; prevent spawn inside geometry/water without escape.
- Boats: static water level for physics baseline; simplified buoyancy/kinematic movement server authoritative; client visual rocking only; seats attach coherently, exit safe, prevent teleporting/cargo dupe, persist fuel and state. No dynamic bases.
- Diving: query water volumes and actual head submersion; oxygen drains/recovers according to data, no underwater gunfire; validate harvest reach and accessible route. If disconnected submerged, keep consistent server state.
- Combat: tunable recoil, range, damage, penetration only if warranted, armor by zones, low TTK as an intent; integrate animation and audio; server checks ammo, cooldown and legal origin. Reject invalid aim/rates. Blood/impact VFX separate from authoritative health.
- AI: limited guards, NavMesh baked or built for selected walkable templates; perception and pursuit limits prevent chasing through ocean; no sea patrol in first release. Ensure low-online viability and safe despawn.
- Events/economy: data-defined trigger conditions, cooldown, duration, eligible location, public indicator, reward table, cleanup. Server prevents double trigger and farming. Safe zone entry/exit authoritative; validate trade position and capacity. Respawn rates bounded by configured population/activity; avoid rewarding low-online abuse; test before tuning.
- Weather: shared seed/time and finite transitions, local effects. Server authoritative visibility-related gameplay only where tested, no client option giving unfair advantage. Day/night and visual water persist consistently.
- UI: explicit pending/failed operations, disabled states only for valid reasons. Rebind controls, resolution/audio/graphics, input focus, reconnect and error messaging. Never let UI execute economy directly.

## 7. Build/release
Windows client and standalone headless server as target; confirm OS coverage with team. Pin package versions, use batch build scripts, version/build ID + protocol/content version; separate config/docs, verify clean-machine start. Server no HDRP rendering/audio. Save outside executable install path. CI build/test after authorized repo setup, don't promise licensed Unity CI or paid runners. Keep licensing/third-party notices and build hashes. Steam integration after itch and legal/distribution readiness. See TESTING.md.
