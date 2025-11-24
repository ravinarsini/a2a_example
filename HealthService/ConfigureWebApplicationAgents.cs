csharp ..\HealthService\AgentServiceConfiguration\ConfigureWebApplicationAgents.cs
using HealthAgent.Services.Agents.Narrative;
using HealthAgent.Services.Agents;
using HealthAgent.Services.Agents.Proxies;
using A2A;
using A2A.AspNetCore;
using HealthAgent.Services.Agents.Clinical;

namespace HealthService.AgentServiceConfiguration
{
    public class ConfigureWebApplicationAgents
    {
        public static void ConfigureAgents(WebApplicationBuilder builder)
        {
            // Register agents in DI
            builder.Services.AddSingleton<NarrativeAgent>();
            builder.Services.AddSingleton<ClinicalAgent>();

            // Register the A2A TaskManager as a singleton so all agents share the same instance.
            builder.Services.AddSingleton<A2A.ITaskManager, A2A.TaskManager>();

            // Register HttpClient for A2A proxy agents
            builder.Services.AddHttpClient();

            // Register a factory for creating A2A HTTP proxy agents
            builder.Services.AddSingleton<Func<string, string, A2AHttpProxyAgent>>(sp =>
            {
                var httpClientFactory = sp.GetRequiredService<IHttpClientFactory>();
                return (agentBaseUrl, agentName) =>
                {
                    var httpClient = httpClientFactory.CreateClient();
                    return new A2AHttpProxyAgent(httpClient, agentBaseUrl, agentName);
                };
            });
        }

        public static void ConfigureA2AEndpoints(WebApplication app)
        {
            // Resolve the shared TaskManager from DI (singleton)
            var taskManager = app.Services.GetRequiredService<A2A.ITaskManager>();

            // Resolve and attach ClinicalAgent to the shared TaskManager
            var clinicalAgent = app.Services.GetRequiredService<ClinicalAgent>();
            clinicalAgent.Attach(taskManager);

            // Map the A2A HTTP endpoints for external clients (frontend, other processes)
            app.MapA2A(taskManager, "/ClinicalAgent");
            app.MapWellKnownAgentCard(taskManager, "/ClinicalAgent");

            // If you have more agents, resolve and attach them similarly:
            // var narrativeAgent = app.Services.GetRequiredService<NarrativeAgent>();
            // narrativeAgent.Attach(taskManager);
            // app.MapA2A(taskManager, "/NarrativeAgent");
            // app.MapWellKnownAgentCard(taskManager, "/NarrativeAgent");
        }
    }
}