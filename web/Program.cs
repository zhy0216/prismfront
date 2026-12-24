using System.Runtime.InteropServices.JavaScript;
using twodog;

Engine.RegisterWebPluginsInitializer(TwoDogWebBoot.PluginsInitializer());
var engine = new Engine("Prismfront", args: args);
try
{
    engine.Start();
    // Run hands the loop to the browser. Sample completed engine frames because
    // requestAnimationFrame can keep firing after Godot stops.
    long nextPulse = 0;
    engine.Run(() =>
    {
        long now = Environment.TickCount64;
        if (now < nextPulse || !OperatingSystem.IsBrowser()) return;
        nextPulse = now + 1000;
        try { JSHost.GlobalThis.SetProperty("prismFrame", (double)now); }
        catch (JSException) { nextPulse = long.MaxValue; } // Diagnostics must never stop the game.
    });
}
catch
{
    await engine.DisposeAsync();
    throw;
}
