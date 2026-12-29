
using HostAnnotation.Common;
using HostAnnotation.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using System.Text.RegularExpressions;

internal class Program {

    private static async Task Main(string[] args) {

        using IHost host = Host.CreateDefaultBuilder(args)
            .ConfigureLogging(logging => {
                logging.ClearProviders();
                logging.AddSimpleConsole(options =>
                {
                    options.SingleLine = true;
                    options.TimestampFormat = "[yyyy-MM-dd HH:mm:ss] ";
                    options.IncludeScopes = false;
                });
                logging.AddDebug();
                logging.SetMinimumLevel(LogLevel.Information);
            })
            .ConfigureServices((context, services) => {

                // Bind Database section to DatabaseOptions and register IOptions<DatabaseOptions>.
                services.Configure<DatabaseOptions>(context.Configuration.GetSection("Database"));

                // Add the account service.
                services.AddSingleton<IAccountService, AccountService>();

                // Add the account service.
                services.AddSingleton<IAccountService, AccountService>();

                // Add the annotation service.
                services.AddSingleton<IAnnotationService, AnnotationService>();

                // Add the curated word service.
                services.AddSingleton<ICuratedWordService, CuratedWordService>();

                // Add the Person service.
                services.AddSingleton<IPersonService, PersonService>();

                // Add the Taxonomy service.
                services.AddSingleton<ITaxonomyService, TaxonomyService>();

                // Add the token service.
                services.AddSingleton<ITokenService, TokenService>();
            })
            .Build();

        // Get a logger from DI
        var logger = host.Services.GetRequiredService<ILogger<Program>>();

        // Validate the args
        if (args == null || args.Length < 1) {
            LogBasicUsage(logger);
            return;
        }

        // Get and validate the action code.
        string? actionCode = args[0];
        if (string.IsNullOrEmpty(actionCode)) {
            logger.LogError("Invalid action code");
            LogBasicUsage(logger);
            return;
        } else {
            actionCode = actionCode.Trim().ToLower();
        }

        // Log a start message
        logger.LogInformation("Started HostAnnotationConsole with action code '{ActionCode}'", actionCode);
        
        // Start the host to start hosted services.
        await host.StartAsync();

        // Run the synchronous work on the thread-pool to avoid blocking the caller thread.
        var sw = System.Diagnostics.Stopwatch.StartNew();

        int hostCount = 0;

        try {
            switch (actionCode) {

                case Names.ConsoleActionCode.AnnotateHostGroup:
                    hostCount = await AnnotateHostGroup(args, host);
                    break;

                case Names.ConsoleActionCode.AnnotateHosts:
                    hostCount = await AnnotateHosts(args, host);
                    break;

                case Names.ConsoleActionCode.NormalizeAnnotatedCommonNames:
                    await NormalizeAnnotatedCommonNames(args, host);
                    break;

                case Names.ConsoleActionCode.NormalizeIdpccCommonNames:
                    await NormalizeIdpccCommonNames(args, host);
                    break;

                case Names.ConsoleActionCode.PostProcessAnnotations:
                    await PostProcessAnnotations(args, host);
                    break;

                default:
                    logger.LogWarning("Unknown action code supplied: {ActionCode}", actionCode);
                    LogBasicUsage(logger);
                    break;
            }
        }
        catch (Exception ex) {
            logger.LogError(ex, "Unhandled exception during execution");
        }

        // Stop the stopwatch and write the elapsed time to stdout.
        sw.Stop();
        LogElapsedTime(logger, sw);

        await host.StopAsync();
    }

    // Call the AnnotationService.annotateHostGroup method.
    private static async Task<int> AnnotateHostGroup(string[] args_, IHost host_) {

        int hostCount = 0;

        // Resolve the service and logger.
        using var scope = host_.Services.CreateScope();
        var annotationService = scope.ServiceProvider.GetRequiredService<IAnnotationService>();
        var logger = scope.ServiceProvider.GetRequiredService<ILogger<Program>>();

        // Parse action-specific arguments (excluding actionCode).
        var parseResult = ParseAnnotateHostGroupArgs(args_.Skip(1).ToArray());
        if (!parseResult.success) {
            logger.LogError("Usage:");
            logger.LogError("  HostAnnotationConsole annotate_host_group group_id=<id> [max_hosts=<n>]");
            logger.LogError("");
            logger.LogError("Examples:");
            logger.LogError("  HostAnnotationConsole annotate_host_group group_id=123");
            logger.LogError("  HostAnnotationConsole annotate_host_group group_id=123 max_hosts=50");
            logger.LogError("  HostAnnotationConsole annotate_host_group 123 50");

            // Stop the host and exit.
            await host_.StopAsync();
            return 0;
        }

        // Log the request
        logger.LogInformation("Running annotateHostGroup for group {GroupId}, maxHosts={MaxHosts}",
            parseResult.groupId, parseResult.maxHosts?.ToString() ?? "null");

        // Run the synchronous work on the thread-pool to avoid blocking the caller thread.
        hostCount = await annotationService.annotateHostGroup(parseResult.groupId, parseResult.maxHosts);

        logger.LogInformation("annotateHostGroup finished and processed {HostCount} hosts", hostCount);

        return hostCount;
    }

    // Call the AnnotationService.annotateHosts method.
    private static async Task<int> AnnotateHosts(string[] args_, IHost host_) {

        // Resolve the service and logger.
        using var scope = host_.Services.CreateScope();
        var annotationService = scope.ServiceProvider.GetRequiredService<IAnnotationService>();
        var logger = scope.ServiceProvider.GetRequiredService<ILogger<Program>>();

        if (args_.Length < 1) {
            logger.LogError($"The host IDs parameter is required");
            return 0;
        }

        var hostIDs = new List<int>();

        var strHostIDs = args_[1];
        if (string.IsNullOrEmpty(strHostIDs)) {
            logger.LogError($"The host IDs parameter is empty");
            return 0;
        }

        foreach (var strHostID in strHostIDs.Split(",", StringSplitOptions.RemoveEmptyEntries)) {

            if (!int.TryParse(strHostID, out var hostID)) {
                logger.LogError($"Unable to parse host ID {strHostID} as an integer");
                continue;
            }

            hostIDs.Add(hostID);
        }

        if (hostIDs.Count == 0) {
            logger.LogError($"The host IDs parameter could not be converted to integers");
            return 0;
        }


        int hostCount = await annotationService.annotateHosts(hostIDs);

        /*
        // Log the request
        logger.LogInformation("Running annotateHosts for group {GroupId}, maxHosts={MaxHosts}",
                parseResult.groupId, parseResult.maxHosts?.ToString() ?? "null");

        // Run the synchronous work on the thread-pool to avoid blocking the caller thread.
        hostCount = await annotationService.annotateHosts();*/

        logger.LogInformation("annotateHostGroup finished and processed {HostCount} hosts", hostCount);

        return hostCount;
    }


    private static void LogBasicUsage(ILogger<Program> logger_) {
        logger_.LogError("Usage:");
        logger_.LogError("\tHostAnnotationConsole <action code> <action-specific parameters>");
    }

    private static void LogElapsedTime(ILogger<Program> logger_, System.Diagnostics.Stopwatch sw_) {

        var endedAt = DateTime.Now;
        var elapsed = sw_.Elapsed;
        string elapsedText = "";

        if (elapsed.Days > 0) {
            elapsedText += elapsed.Days == 1
                ? "1 day"
                : $"{elapsed.Days} days";
        }
        if (elapsed.Hours > 0) {
            if (elapsedText.Length > 0) { elapsedText += ", "; }
            elapsedText += elapsed.Hours == 1
                ? "1 hour"
                : $"{elapsed.Hours} hours";
        }
        if (elapsed.Minutes > 0) {
            if (elapsedText.Length > 0) { elapsedText += ", "; }
            elapsedText += elapsed.Minutes == 1
                ? "1 minute"
                : $"{elapsed.Minutes} minutes";
        }
        if (elapsed.Seconds > 0) {
            if (elapsedText.Length > 0) { elapsedText += ", "; }
            elapsedText += elapsed.Seconds == 1
                ? "1 second"
                : $"{elapsed.Seconds} seconds";
        }
        if (elapsed.Milliseconds > 0) {
            if (elapsedText.Length > 0) { elapsedText += ", "; }
            elapsedText += elapsed.Milliseconds == 1
                ? "1 millisecond"
                : $"{elapsed.Milliseconds} milliseconds";
        }

        logger_.LogInformation("Ended on {EndDate} at {EndTime}", endedAt.ToString("MM/dd/yy"), endedAt.ToString("h:mmtt"));
        logger_.LogInformation("Total running time: {ElapsedTime}", elapsedText);
    }


    private static async Task<bool> NormalizeAnnotatedCommonNames(string[] args_, IHost host_) {

        int? groupID = null;
        if (args_.Length > 1) {
            var strGroupID = args_[1];
            if (!string.IsNullOrEmpty(strGroupID) && int.TryParse(strGroupID, out int testGroupID)) {
                groupID = testGroupID;
            }
        }

        // Resolve the service and logger.
        using var scope = host_.Services.CreateScope();
        var annotationService = scope.ServiceProvider.GetRequiredService<IAnnotationService>();
        var logger = scope.ServiceProvider.GetRequiredService<ILogger<Program>>();

        var result = await annotationService.normalizeAnnotatedCommonNames(groupID);
        // normalizeAnnotatedSynonyms();
        if (result.isFailure) {
            logger.LogError(result.getErrorMessage());
        } else {
            var message = result.value ?? "Annotated common names were normalized";
            logger.LogInformation($"\n\n{message}\n\n");
        }

        return true;
    }


    private static async Task<bool> NormalizeIdpccCommonNames(string[] args_, IHost host_) {

        // Resolve the service and logger.
        using var scope = host_.Services.CreateScope();
        var annotationService = scope.ServiceProvider.GetRequiredService<IAnnotationService>();
        var logger = scope.ServiceProvider.GetRequiredService<ILogger<Program>>();

        var result = await annotationService.normalizeIdpccCommonNames();
        if (result.isFailure) {
            logger.LogError(result.getErrorMessage());
        } else {
            var message = result.value ?? "iDPCC common names were normalized";
            logger.LogInformation($"\n\n{message}\n\n");
        }

        return true;
    }

    // Parse parameters for annotateHostGroup from the command line arguments.
    private static (bool success, int groupId, int? maxHosts) ParseAnnotateHostGroupArgs(string[] args) {

        int? groupId = null;
        int? maxHosts = null;

        foreach (var raw in args) {
            if (string.IsNullOrWhiteSpace(raw)) { continue; }

            var arg = raw.Trim();

            // key=value style
            if (arg.Contains('=')) {
                var parts = arg.Split('=', 2);
                var key = parts[0].Trim().ToLowerInvariant();
                var val = parts[1].Trim();

                if (key == "group_id" || key == "groupid" || key == "group") {
                    if (int.TryParse(val, out var gid)) { groupId = gid; }
                } else if (key == "max_hosts" || key == "maxhosts" || key == "max") {
                    if (int.TryParse(val, out var mh)) { maxHosts = mh; }
                }
                continue;
            }

            // positional numeric values: first numeric -> groupId, second -> maxHosts
            if (int.TryParse(arg, out var numeric)) {
                if (!groupId.HasValue) { groupId = numeric; } else if (!maxHosts.HasValue) { maxHosts = numeric; }
                continue;
            }

            // Unknown token - ignore but indicate failure
            return (false, 0, null);
        }

        if (!groupId.HasValue) {
            return (false, 0, null);
        }

        return (true, groupId.Value, maxHosts);
    }


    // TODO: test this!!!
    private static async Task<bool> PostProcessAnnotations(string[] args_, IHost host_) {

        // Resolve the service and logger.
        using var scope = host_.Services.CreateScope();
        var annotationService = scope.ServiceProvider.GetRequiredService<IAnnotationService>();
        var logger = scope.ServiceProvider.GetRequiredService<ILogger<Program>>();

        if (args_.Length < 1) {
            logger.LogError("Invalid group_ids parameter (missing)");
            return false;
        }

        var strGroupIDs = args_[1];
        if (string.IsNullOrEmpty(strGroupIDs)) {
            logger.LogError("Invalid group_ids parameter (empty)");
            return false;
        }

        var groupIDs = new List<int>();

        foreach (var strGroupID in strGroupIDs.Split(",", StringSplitOptions.RemoveEmptyEntries)) {

            if (!int.TryParse(strGroupID, out var groupID)) {
                logger.LogError($"Unable to parse group ID {strGroupID} as an integer");
                return false;
            }
            
            groupIDs.Add(groupID);
        }

        // Post-process the annotations
        var result = await annotationService.postProcessAnnotations(groupIDs);

        if (result.isFailure) {
            logger.LogError(result.getErrorMessage());
        } else {
            var message = result.value ?? $"Annotations in host groups {strGroupIDs} were post-processed";
            logger.LogInformation($"\n\n{message}\n\n");
        }

        return true;
    }

}