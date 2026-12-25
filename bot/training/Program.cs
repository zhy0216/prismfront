using Prismfront.Bot.Training;

if (args is ["--help"])
{
    Console.WriteLine(Options.Help);
    return 0;
}
using var stop = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) => { e.Cancel = true; stop.Cancel(); };
try
{
    if (args is ["--check"])
    {
        TrainerChecks.Run();
        Console.WriteLine("TRAINER_CHECKS_OK");
        return 0;
    }
    var config = Options.Parse(args);
    if (config.Phase == "challenge") Challenge.Run(config, stop.Token);
    else new Trainer(config, stop.Token).Run();
    return 0;
}
catch (OperationCanceledException) when (stop.IsCancellationRequested)
{
    Console.Error.WriteLine("Training stopped. Completed reports remain in the output directory.");
    return 130;
}
catch (ArgumentException error)
{
    Console.Error.WriteLine(error.Message);
    Console.Error.WriteLine(Options.Help);
    return 2;
}
catch (Exception error) when (error is InvalidDataException or IOException or System.Text.Json.JsonException
    or UnauthorizedAccessException or InvalidOperationException)
{
    Console.Error.WriteLine(error.Message);
    return 1;
}
