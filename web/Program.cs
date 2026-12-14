using twodog;

Engine.RegisterWebPluginsInitializer(TwoDogWebBoot.PluginsInitializer());
var engine = new Engine("Prismfront", args: args);
try
{
    engine.Start();
    // The browser owns the main loop after Run returns.
    engine.Run();
}
catch
{
    await engine.DisposeAsync();
    throw;
}
