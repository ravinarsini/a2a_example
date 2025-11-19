using Microsoft.Extensions.Logging;
using System.CommandLine;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace A2A.Host;

/// <summary>
/// This is a port of the A2A cli from the Google project. Adding this to help ensure we have feature parity.
/// Now with intelligent routing to health or travel agents based on query content.
/// </summary>
public static class A2ACli
{
    public static Task<int> Main(string[] args)
    {
        // Create root command with options
        var rootCommand = new RootCommand("A2A CLI Client - Intelligent Agent Router")
        {
            s_agentOption,
            s_sessionOption,
            s_historyOption,
            s_usePushNotificationsOption,
            s_pushNotificationReceiverOption,
            s_autoRouteOption,
            s_healthAgentOption,
            s_travelAgentOption
        };

        // Set the handler for the root command
        rootCommand.SetHandler(async (agent, session, history, usePushNotifications, pushNotificationReceiver, autoRoute, healthAgent, travelAgent) =>
        {
            await RunCliAsync(agent, session, history, usePushNotifications, pushNotificationReceiver, autoRoute, healthAgent, travelAgent, CancellationToken.None);
        }, s_agentOption, s_sessionOption, s_historyOption, s_usePushNotificationsOption, s_pushNotificationReceiverOption, s_autoRouteOption, s_healthAgentOption, s_travelAgentOption);

        // Run the command
        return rootCommand.InvokeAsync(args);
    }

    #region private
    private static readonly Option<string> s_agentOption = new("--agent", () => "", "Agent URL (leave empty for auto-routing)");
    
    private static readonly Option<string> s_sessionOption = new("--session", () => "0", "Session ID (0 for new session)");
    
    private static readonly Option<bool> s_historyOption = new("--history", "Show task history");
    
    private static readonly Option<bool> s_usePushNotificationsOption = new("--use-push-notifications", "Enable push notifications");
    
    private static readonly Option<string> s_pushNotificationReceiverOption = new("--push-notification-receiver", () => "http://localhost:5000", "Push notification receiver URL");

    private static readonly Option<bool> s_autoRouteOption = new("--auto-route", () => true, "Automatically route to appropriate agent based on query");

    private static readonly Option<string> s_healthAgentOption = new("--health-agent", () => "http://localhost:5001/healthagent", "Health agent URL");

    private static readonly Option<string> s_travelAgentOption = new("--travel-agent", () => "http://localhost:5000/travelagent", "Travel agent URL");

    private static readonly JsonSerializerOptions s_jsonOptions = new()
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    private static readonly JsonSerializerOptions s_indentOptions = new() { WriteIndented = true };

    private static async Task RunCliAsync(
        string agentUrl,
        string session,
        bool history,
        bool usePushNotifications,
        string pushNotificationReceiver,
        bool autoRoute,
        string healthAgentUrl,
        string travelAgentUrl,
        CancellationToken cancellationToken)
    {
        // Set up the logging
        using var loggerFactory = LoggerFactory.Create(builder =>
        {
            builder.AddConsole();
            builder.SetMinimumLevel(LogLevel.Information);
        });
        var logger = loggerFactory.CreateLogger("A2AClient");

        try
        {
            // Show capabilities if auto-routing is enabled
            if (autoRoute && string.IsNullOrEmpty(agentUrl))
            {
                Console.WriteLine(AgentRouter.GetAgentCapabilities());
                Console.WriteLine("Auto-routing is enabled. Your queries will be automatically directed to the appropriate agent.\n");
            }

            // Create or use provided session ID
            string sessionId = session == "0" ? Guid.NewGuid().ToString("N") : session;

            // Main interaction loop
            bool continueLoop = true;
            while (continueLoop)
            {
                string taskId = Guid.NewGuid().ToString("N");

                continueLoop = await CompleteTaskAsync(
                    agentUrl,
                    autoRoute,
                    healthAgentUrl,
                    travelAgentUrl,
                    history,
                    usePushNotifications,
                    pushNotificationReceiver,
                    taskId,
                    sessionId,
                    logger,
                    cancellationToken);
            }
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "An error occurred while running the A2ACli");
            return;
        }
    }

    private static async Task<bool> CompleteTaskAsync(
        string fixedAgentUrl,
        bool autoRoute,
        string healthAgentUrl,
        string travelAgentUrl,
        bool showHistory,
        bool usePushNotifications,
        string pushNotificationReceiver,
        string taskId,
        string sessionId,
        ILogger logger,
        CancellationToken cancellationToken)
    {
        // Get user prompt
        Console.Write("\n💬 What do you want to ask? (:q or quit to exit): ");
        string? prompt = Console.ReadLine();
        if (string.IsNullOrWhiteSpace(prompt))
        {
            Console.WriteLine("⚠️  Request cannot be empty.");
            return true;
        }

        if (prompt is ":q" or "quit")
        {
            Console.WriteLine("👋 Goodbye!");
            return false;
        }

        // Determine which agent to use
        string agentUrl = fixedAgentUrl;
        string agentType = "unknown";

        if (autoRoute && string.IsNullOrEmpty(fixedAgentUrl))
        {
            agentType = AgentRouter.ClassifyPrompt(prompt);
            agentUrl = AgentRouter.GetAgentUrl(agentType, healthAgentUrl, travelAgentUrl);
            
            string agentEmoji = agentType == "health" ? "🏥" : "🌍";
            string agentName = agentType == "health" ? "Health" : "Travel";
            Console.WriteLine($"\n{agentEmoji} Routing to {agentName} Agent ({agentUrl})...\n");
        }
        else if (string.IsNullOrEmpty(agentUrl))
        {
            // Default to travel agent if not specified
            agentUrl = travelAgentUrl;
        }

        try
        {
            // Create the card resolver and get agent card
            var cardResolver = new A2ACardResolver(new Uri(agentUrl));
            var card = await cardResolver.GetAgentCardAsync(cancellationToken);

            // Parse notification receiver URL
            var notificationReceiverUri = new Uri(pushNotificationReceiver);
            string notificationReceiverHost = notificationReceiverUri.Host;
            int notificationReceiverPort = notificationReceiverUri.Port;

            // Create A2A client
            var client = new A2AClient(new Uri(card.Url));

            // Create message with text part
            var message = new AgentMessage
            {
                Role = MessageRole.User,
                Parts =
                [
                    new TextPart
                    {
                        Text = prompt
                    }
                ]
            };

            // Create payload for the task
            var payload = new MessageSendParams()
            {
                Configuration = new()
                {
                    AcceptedOutputModes = ["text"]
                },
                Message = message
            };

            // Add push notification configuration if enabled
            if (usePushNotifications)
            {
                payload.Configuration.PushNotification = new PushNotificationConfig
                {
                    Url = $"http://{notificationReceiverHost}:{notificationReceiverPort}/notify",
                    Authentication = new PushNotificationAuthenticationInfo
                    {
                        Schemes = ["bearer"]
                    }
                };
            }

            AgentTask? agentTask = null;

            var jsonOptions = new JsonSerializerOptions
            {
                PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
                DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull
            };

            // Process the task (non-streaming for now)
            agentTask = await client.SendMessageAsync(payload, cancellationToken) as AgentTask;
            
            // Display response
            Console.WriteLine($"\n📋 Response:");
            Console.WriteLine("─────────────────────────────────────────────────────────");
            agentTask?.Artifacts?
                .SelectMany(artifact => artifact.Parts.OfType<TextPart>())
                .ToList()
                .ForEach(textPart => Console.WriteLine(textPart.Text));
            Console.WriteLine("─────────────────────────────────────────────────────────");

            if (showHistory)
            {
                Console.WriteLine("\n📜 History:");
                var taskResponse = await client.GetTaskAsync(taskId, cancellationToken);

                // Display history
                if (taskResponse.History != null)
                {
                    taskResponse.History
                        .SelectMany(artifact => artifact.Parts.OfType<TextPart>())
                        .ToList()
                        .ForEach(textPart => Console.WriteLine($"  {textPart.Text}"));
                }
            }

            // If the task requires more input, continue the interaction
            if (agentTask?.Status.State == TaskState.InputRequired)
            {
                return await CompleteTaskAsync(
                    fixedAgentUrl,
                    autoRoute,
                    healthAgentUrl,
                    travelAgentUrl,
                    showHistory,
                    usePushNotifications,
                    pushNotificationReceiver,
                    taskId,
                    sessionId,
                    logger,
                    cancellationToken);
            }
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error communicating with agent");
            Console.WriteLine($"\n❌ Error: {ex.Message}");
            
            if (autoRoute && string.IsNullOrEmpty(fixedAgentUrl))
            {
                Console.WriteLine($"💡 Tip: The {agentType} agent might not be running. Make sure the agent server is started.");
            }
        }

        // Task is complete
        return true;
    }
    #endregion
}