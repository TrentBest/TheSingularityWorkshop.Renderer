# Multi-obstruction Observatory proof

Run:

```bash
dotnet run --project samples/MultiObstructionObservatoryProof/MultiObstructionObservatoryProof.csproj --configuration Release -- artifacts/multi-obstruction-observatory
```

The executable uses Renderer’s public `ObstructionVisibility.AssessAgainstMany` API with one subject rectangle and two overlapping opaque, known-filled obstruction rectangles. Their individual overlap percentages sum to more than 100%, but their geometric union covers the subject exactly once.

The same obstruction set is assessed for two channels:
- **Visible:** both walls block the channel, so the subject is fully covered and may be omitted from that channel.
- **Thermal:** neither wall blocks the channel, so the same subject remains eligible.

Outputs:
- `visibility-trace.json` — structured decision and fixture provenance.
- `multi-obstruction-observatory.svg` — inspectable visual proof.

**Evidence boundary:** deterministic CPU-side axis-aligned rectangle union and channel policy. This is not pixel-mask visibility, mesh silhouette resolution, a physical thermal model, GPU output, or a production world feed.
