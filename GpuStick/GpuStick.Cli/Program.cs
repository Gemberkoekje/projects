using GpuStick.Cli;

Console.OutputEncoding = System.Text.Encoding.UTF8;

switch (args.FirstOrDefault(string.Empty))
{
    case "run":
        var request = RunRequest.Parse(args[1..]);
        if (request.IsValid)
        {
            return await new RunCommand(request.Value, TimeProvider.System).Run();
        }

        foreach (var message in request.Messages)
        {
            await Console.Error.WriteLineAsync($"gpu: {message.Message}");
        }

        await Console.Error.WriteLineAsync($"\n{RunRequest.Usage}");
        return ExitCodes.Usage;

    case "status":
        using (var connection = new Connection())
        {
            if (!await connection.Open(new ClientMessage { Kind = ClientMessageKind.Status }, TimeSpan.FromSeconds(3)))
            {
                Console.WriteLine("GPU Stick isn't running. Ask the user to start it.");
                return ExitCodes.AskUser;
            }

            var answers = await connection.Receive();
            Console.WriteLine(answers.Count > 0 ? answers[0].Text : "GPU Stick doesn't answer.");
            return answers.Count > 0 ? ExitCodes.Ok : ExitCodes.AskUser;
        }

    case "watch":
        return await WatchCommand.Run();

    case "there":
        return await ThereCommand.Run(args[1..]);

    case "" or "help" or "--help" or "-h" or "/?":
        Console.WriteLine(RunRequest.Usage);
        return ExitCodes.Ok;

    default:
        await Console.Error.WriteLineAsync($"gpu: Unknown command {args[0]}.\n\n{RunRequest.Usage}");
        return ExitCodes.Usage;
}
