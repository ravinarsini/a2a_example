using Microsoft.Extensions.Logging;
using System.Net.Http.Headers;
using System.Text.Json;
using A2A;
using HealthAgent.Services.Contracts;
using Microsoft.AspNetCore.Http;

namespace HealthAgent.Services.Agents.Narrative
{
    public class NarrativeAgent
    {
        private readonly ILogger<NarrativeAgent> _logger;
        private readonly IHttpContextAccessor _httpContextAccessor;
        private readonly IPatientService _patientService;
        private ITaskManager _taskManager;

        public NarrativeAgent(ILogger<NarrativeAgent> logger, IHttpContextAccessor httpContextAccessor,
            IPatientService patientService)
        {
            _logger = logger;
            _httpContextAccessor = httpContextAccessor;
            _patientService = patientService;
        }

        public void Attach(ITaskManager taskManager)
        {
            _taskManager = taskManager;
            _taskManager.OnMessageReceived = ProcessMessageAsync;
            _taskManager.OnAgentCardQuery = GetAgentCardAsync;
        }

        private async Task<A2AResponse> ProcessMessageAsync(MessageSendParams messageSendParams,
            CancellationToken cancellationToken)
        {
            var httpContext = _httpContextAccessor.HttpContext;
            if (httpContext is null)
            {
                throw new A2AException("Agent only supports HTTP requests");
            }
            var authorizationHeader = httpContext.Request.Headers["Authorization"];
            var authenticationHeaderValue = new AuthenticationHeaderValue("Bearer", authorizationHeader);
            if (authenticationHeaderValue is null)
            {
                throw new UnauthorizedAccessException("Invalid authorization header");
            }

            var dataPart = messageSendParams.Message.Parts[0].AsDataPart();
            var payload = dataPart.Data["payload"];
            var narrativeAgentRequest = JsonSerializer.Deserialize<NarrativeAgentRequest>(payload);
            var useCache = narrativeAgentRequest.UseCache;

            try
            {
                var patientNarrative =
                    await _patientService.GetPatientNarrative(authenticationHeaderValue, "table", null, useCache);

                return new AgentMessage()
                {
                    Role = MessageRole.Agent,
                    MessageId = Guid.NewGuid().ToString(),
                    ContextId = messageSendParams.Message.ContextId,
                    Parts =
                {
                    new TextPart()
                    {
                        Text = patientNarrative ?? string.Empty,
                    }
                }
                };
            }
            catch (Exception e)
            {
                _logger.LogError(e, "Error while executing narrative agent");
                throw;
            }
        }

        private Task<AgentCard> GetAgentCardAsync(string agentUrl, CancellationToken cancellationToken)
        {
            if (cancellationToken.IsCancellationRequested)
            {
                return Task.FromCanceled<AgentCard>(cancellationToken);
            }

            var capabilities = new AgentCapabilities()
            {
                Streaming = false,
                PushNotifications = false,
            };

            return Task.FromResult(new AgentCard()
            {
                Name = "Narrative Agent",
                Description = "...",
                Url = agentUrl,
                Version = "1.0.0",
                DefaultInputModes = ["text"],
                DefaultOutputModes = ["text"],
                Capabilities = capabilities,
                Skills = []
            });
        }
    }
}
