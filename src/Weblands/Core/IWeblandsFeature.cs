namespace Weblands.Core
{
    // One per feature. Added from WeblandsPlugin.Awake: WeblandsRegistry.AddFeature(new GloamOreFeature());
    // See Core/README.md for the rules (identity first, no placement in code).
    internal interface IWeblandsFeature
    {
        // For logs, e.g. "GloamOre".
        string Name { get; }

        // Clone + register ONLY: names, tokens, m_dropPrefab, drops, conversions, translations.
        // Must not touch visuals. Runs for every feature before any feature's ApplyVisuals.
        void RegisterIdentity(RegistryContext ctx);

        // Visuals, materials, effects. Runs after every feature's identity stage, in its own try/catch,
        // and only if this feature's RegisterIdentity succeeded. A failure leaves the donor look.
        void ApplyVisuals(RegistryContext ctx);
    }
}
