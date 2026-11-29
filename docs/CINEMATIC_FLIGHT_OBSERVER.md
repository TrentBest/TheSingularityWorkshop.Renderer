# Cinematic flight: observer and horizon contract

**Status:** implementation contract for the raWWar planetary-descent vertical slice  
**Branch:** `development`  
**Scope:** Renderer responsibility only; this document does not claim a complete frame pipeline.

## The experience target

A pilot seated inside a spacecraft must perceive one continuous world while the craft travels from orbit through atmosphere, over terrain and a city, and into a spaceport landing approach. The view must be attached to the craft and pilot station. It must not be a free camera that happens to follow an independently animated vehicle.

The camera is an observer in the world, not the owner of the world.

## Ownership

| Concern | Owner | Renderer responsibility |
|---|---|---|
| Vehicle position, orientation, velocity, angular velocity | Physics / vehicle dynamics | Consume a stable snapshot; never modify it |
| Pilot eye position and cockpit mounting transform | Experience / pilot station | Receive observer transform derived from authoritative vehicle pose |
| Lens field of view, aspect, clipping and projection | Camera/presentation configuration | Validate and carry view/projection matrices |
| World geometry, atmosphere, lighting and material inputs | Environment / Physics / authored content | Select observer-appropriate representations |
| Visibility, event horizons, refresh cadence and reuse | Renderer | Decide what is needed and when |
| GPU resources, shaders, rasterization and presentation | Visualize | Consume the selected frame and resources |
| Canopy, HUD, instruments, interaction and accessibility | Experience / GUI | Keep cockpit composition distinct from world truth |

## Observer construction

The Experience supplies an immutable observer sample for a simulation revision:

- world-space eye position derived from the vehicle rigid-body pose and pilot-station mounting transform;
- world-space orientation derived from the same pose;
- view matrix computed from that pose;
- projection matrix computed from explicit lens and viewport configuration;
- viewport dimensions and aspect ratio;
- observer revision, simulation tick/time, and coordinate-unit declaration;
- optional intent/importance signals, such as landing approach, inspection, or interaction.

The existing `RenderView` carries finite observer position plus view and projection matrices. It does not currently carry viewport dimensions, simulation revision, or coordinate-unit metadata. The host must not smuggle those facts into arbitrary matrix conventions. If a concrete consumer needs them for correctness or invalidation, add explicit fields with tests rather than relying on implicit global state.

## Camera rules

1. The eye transform is attached to the pilot station, not to the vehicle origin.
2. Camera orientation follows the authoritative vehicle orientation. Any head-look offset is a separate, bounded observer input and never changes vehicle attitude.
3. Translation and rotation use the same coordinate-frame contract as Physics. Do not mix local and world transforms.
4. Projection is built from actual viewport dimensions and an explicit field of view. Resize changes projection and observer revision.
5. Near/far clipping and depth precision must be chosen for the scene scale. A single enormous depth range is not an acceptable substitute for scale-aware representation.
6. Camera shake, canopy vibration, lens effects and HUD animation are presentation channels. They cannot feed back into rigid-body state.
7. The camera must remain continuous across orbit, atmospheric entry, city flyover and landing. No stage transition may teleport the view or replace the world with a disconnected backdrop.

## Event Horizon policy for descent

Horizon policy must account for more than distance. The landing approach is a correctness/interaction context that promotes the runway, terminal, navigation aids, obstacles and nearby traffic even when distance alone would classify them as distant.

| Horizon / context | Expected representation |
|---|---|
| Orbital approach | Planetary body, limb, star lighting, coarse atmosphere, broad cloud and terrain structure |
| High atmosphere | Curved horizon, layered atmosphere, cloud volumes/meshes, regional terrain and weather |
| Regional flight | Terrain relief, water, city silhouette/massing, major infrastructure and flight hazards |
| Spaceport approach | Runway/pad geometry, approach lights, towers, traffic, surface detail and interaction targets |
| Ground/landing | Contact surfaces, landing gear interaction, local collision-relevant detail and cockpit cues |

These are experience requirements, not fixed universal distance thresholds. The Experience supplies landing/inspection intent; Renderer selects the representation and refresh work. A far-away landing pad may need a richer representation than a nearby irrelevant cloud.

## Invalidation and continuity

A cached horizon representation may be reused only while its source revision, observer coverage, lighting dependencies and horizon freshness policy remain valid. Observer translation/rotation, viewport/projection changes, source geometry revisions, atmosphere changes, and lighting changes can invalidate different parts of the view. Invalidation must be scoped to affected resources; do not regenerate the entire planet for every cockpit frame.

The planet's authoritative state and simulation resolution are never reduced by Renderer. Renderer may select a coarser visual representation, impostor, cached image, or lower refresh cadence, but those are disposable observer-facing products.

## Acceptance evidence

The flight observer slice is not complete until tests or captured evidence demonstrate:

- camera position/orientation derived from vehicle pose and cockpit mount;
- consistent world/local transform handling;
- projection changes on resize and explicit lens changes;
- continuous camera motion through a multi-stage descent;
- landing intent promotes relevant infrastructure and hazards;
- observer/source revision changes invalidate only affected cached output;
- Renderer output remains backend-neutral and does not mutate Physics state;
- visual output is verified separately from headless policy tests.

## Explicit non-goals

Renderer does not integrate vehicle dynamics, invent atmosphere, create city content, author cockpit UI, choose the GPU API, or claim cinematic quality. It decides observer-relative representation and computational work, then hands that work to a presentation consumer.
