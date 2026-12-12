# Weblands.Core: the registry

Features register through `WeblandsRegistry`; they never call Jotunn. The only Jotunn calls are in `JotunnBackend.cs`,
behind `IRegistryBackend`, so a possible Harmony-only backend (see issue #22) could replace it without changing feature code.

## Plugging a feature in

1. Add every new prefab name to `WeblandsIds.cs` as a `const string`. The list is append-only: the names are save keys.
2. Implement `IWeblandsFeature`:

```csharp
internal sealed class ExampleFeature : IWeblandsFeature
{
    public string Name => "Example";

    public void RegisterIdentity(RegistryContext ctx)
    {
        ctx.CloneItem(WeblandsIds.ExampleOre, "IronScrap", "$item_exampleore_weblands", "$item_exampleore_weblands_desc");
        ctx.CloneItem(WeblandsIds.ExampleBar, "Iron", "$item_examplebar_weblands", "$item_examplebar_weblands_desc");
        ctx.AddSmelterConversion("smelter", WeblandsIds.ExampleOre, WeblandsIds.ExampleBar);
        ctx.AddTranslations("English", new Dictionary<string, string>
        {
            { "item_exampleore_weblands", "Example Ore" },          // keys without '$'
            { "item_exampleore_weblands_desc", "..." },
        });
    }

    public void ApplyVisuals(RegistryContext ctx)
    {
        GameObject ore = ctx.Get(WeblandsIds.ExampleOre);
        GameObject model = ctx.LoadAsset<GameObject>("assets/weblands/prefabs/exampleore_weblands.prefab");
        if (!model) return;                                      // no bundle: keep the donor look
        Visuals.HideRenderers(ore);                              // hides every renderer present now ...
        Visuals.AttachModel(ore, model, "attach");               // ... then add ours (not hidden)
        ctx.SetIcon(ore, ctx.LoadAsset<Sprite>("assets/weblands/icons/exampleore.png"));
    }
}
```

3. Add it in `WeblandsPlugin.StartRegistry()`: `WeblandsRegistry.AddFeature(new ExampleFeature());`

The registry runs once per session, on Jotunn's `OnVanillaPrefabsAvailable` (main menu). Do not rely on its order against
Duskwood's handler: look up anything you depend on with `ctx.Require("Duskwood_Weblands")`, which finds it by name and
logs an ERROR (and stops your stage) if it is missing. Clones are idempotent by name. One summary line is logged per run:
`Weblands registry: N features, X identity OK, Y visuals OK, Z failed`.

## Identity first, looks second

- `RegisterIdentity` only clones, names and registers: prefab name, `m_name`/`m_description` tokens, `m_dropPrefab`,
  drops, conversions, translations. Nothing that loads from the bundle.
- `ApplyVisuals` runs only after **every** feature's identity stage, each feature in its own try/catch.
- Why: a server deletes saved objects whose prefab name is not registered. If art breaks, the prefab must still exist,
  wearing the donor look, so no player loses a placed vein, bush or item. Today one exception in `DuskwoodTrees.Register`
  skips all four world prefabs; the registry makes that impossible for new features.
- In `ApplyVisuals`, load and check every asset first, then hide the donor renderers and attach the model, so a missing
  asset leaves the donor look rather than an invisible prefab.
- Smelter conversions are queued and applied after all identity stages, only if the station and both items exist
  (a missing item would make the smelter accept every item).
- `CloneCreature` keeps the donor's `Character.m_name`; set `$enemy_<thing>_weblands` yourself in `RegisterIdentity`.

## Placement lives in YAML only

No spawn, vegetation or location registration in code: no Jotunn `CreatureConfig`/`SpawnConfig`/`CustomVegetation`.
Placement is in `config/expand_world/expand_*_weblands.yaml`. Expand World Data replaces the spawn lists (wiping
Jotunn's), and placing the same prefab from two places stacks it on the same spots. One place, one entry per prefab.
