# Observer presentation modes

**Status:** Validated CPU-side request contract. It does not yet clip volumetric geometry, generate thermal data, composite layers, or publish a Visualize frame.

## Purpose

Representation detail and observation mode answer different questions:

- RendererRepresentation selects how much detail a subject receives (Semantic through Interactive).
- ObserverPresentationMode selects how the same source revision is presented to one observer (NaturalOpaque, Translucent, SectionalCutaway, DepthSlice, or ThermalOccupancyOverlay).

Changing presentation mode must not create a second world, change entity identity, or mutate simulation state.

## Contract

ObserverPresentationRequest is immutable and names the observer, exact source identity and monotonic revision, source coordinate frame and spatial unit, one presentation mode, exactly one PerceptionChannel, explicit ground opacity, and any mode-specific section parameters.

Matches(RenderSceneSnapshot) fails closed unless source identity, revision, coordinate frame, and spatial unit match exactly. A consumer must capture a new request when any of those source fields change.

A section plane uses dot(normal, position) + offset = 0 in the named coordinate frame. The constructor normalizes both normal and offset; zero, non-finite, or default planes are rejected. No handedness, axis, datum, or unit conversion is inferred.

## Mode requirements

| Mode | Required inputs | Channel rule |
|---|---|---|
| NaturalOpaque | Opacity exactly 1 | One defined non-thermal channel |
| Translucent | Opacity strictly between 0 and 1 | One defined non-thermal channel |
| SectionalCutaway | Valid explicit section plane | One defined non-thermal channel |
| DepthSlice | Finite inclusive minimum/maximum depth, minimum ≤ maximum | One defined non-thermal channel |
| ThermalOccupancyOverlay | No geometric slice parameters | Thermal only |

Depth values use the caller's declared coordinate frame and spatial unit. Their sign and axis convention remain caller-defined.

## Ownership and evidence limits

Physics or another world owner supplies immutable authoritative geometry and source revisions. FSM_Dungeon owns reusable underground topology and geology. SingularityBunnies owns rabbit occupancy and biological truth. Renderer owns this observer-specific presentation request and compatibility check. Visualize owns layer composition and backend manifestation. StoryBuilder owns the visitor journey and narrative presentation.

Thermal/occupancy values must arrive from an authoritative domain projection or a separately documented derivation with explicit source fields and assumptions. This contract does not infer temperature, activity, occupancy, or physiology. A selected mode is not proof that the requested visual effect has been generated.

ObserverPresentationRequestTests prove validation, plane normalization, exact source/frame/unit matching, and mode/channel constraints. They do not prove geometric clipping, sensor physics, GPU execution, or end-to-end integration. Existing obstruction channel flags remain policy flags, not physical sensor implementations.
