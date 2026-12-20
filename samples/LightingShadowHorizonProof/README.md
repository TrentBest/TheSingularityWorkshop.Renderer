# Lighting and shadow Event Horizon proof

Run from the repository root with the .NET 10 SDK:

```bash
dotnet run --project samples/LightingShadowHorizonProof/LightingShadowHorizonProof.csproj --configuration Release
```

This CPU-side deterministic proof uses the production Renderer bucket, membership-index, and dependency-graph contracts. Its fixture contains a fixed perimeter light and two soldiers with two moving headlamps each. Each horizon owns independent Lighting and Shadows buckets:

| Horizon | Lighting cadence | Shadow cadence |
| --- | ---: | ---: |
| Near | 30 Hz | 15 Hz |
| Far | 2 Hz | 0.5 Hz |

The frequencies are fixture values, not universal defaults or measured optimums. At the selected observation point, near work is due while far cached output remains reusable. A near light-source revision then invalidates near lighting and its dependent shadows without touching the far caches. Finally, a headlamp crosses horizons through separate lighting-source and shadow-caster membership indexes; only the two affected cohorts are invalidated, and the dependency graph propagates lighting changes to shadows.

The sample writes a machine-readable trace to `artifacts/lighting-shadow-horizon-proof/lighting-shadow-horizon-trace.json`.

**Evidence boundary:** this proves deterministic CPU-side bucket cadence, cache reuse, membership transfer, and selective invalidation. It does not calculate illumination, visibility, geometric occlusion, shadow maps, or GPU performance. Physics remains authoritative for physical causes and simulation cadence; Renderer decides observer-relative presentation work; Visualize owns backend-facing lighting/shadow execution. Reducing visual cadence must never throttle collision, damage, hazard, or other authoritative Physics work.
