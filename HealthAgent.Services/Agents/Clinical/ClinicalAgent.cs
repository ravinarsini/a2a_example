using A2A;
using HealthAgent.Services.Contracts;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Microsoft.SemanticKernel;
using Microsoft.SemanticKernel.Connectors.OpenAI;
using System.Text.Json;

namespace HealthAgent.Services.Agents.Clinical
{
    public class ClinicalAgent : AgentBase
    {
        private readonly ILogger _logger;
        private readonly IHttpContextAccessor _httpContextAccessor;
        private readonly IPatientService _patientService;
        private ITaskManager _taskManager;

        public ClinicalAgent(ILogger logger, IHttpContextAccessor httpContextAccessor, IPatientService patientService) : base()
        {
            _logger = logger;
            _httpContextAccessor = httpContextAccessor;
            _patientService = patientService;
        }

        protected override string ConfigPath => @"Agents/Clinical/ClinicalAgent.yaml";
        protected override string AgentCardPath => @"Agents/Clinical/ClinicalAgentCard.yaml";
        protected override KernelArguments Arguments
        {
            get
            {
                return new KernelArguments(
                new OpenAIPromptExecutionSettings()
                {
                    FunctionChoiceBehavior = FunctionChoiceBehavior.Auto(),
                    ResponseFormat = typeof(ClinicalAgentResponseModel)
                });
            }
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
            var dataPart = messageSendParams.Message.Parts[0].AsDataPart();
            var payload = dataPart.Data["payload"];
            var clinicalAgentRequest = JsonSerializer.Deserialize<ClinicalAgentRequest>(payload);
            var useCache = clinicalAgentRequest.UseCache;

            try
            {
                var clinicalData = await _patientService.GetClinicalData("table", null, useCache);

                return new AgentMessage()
                {
                    Role = MessageRole.Agent,
                    MessageId = Guid.NewGuid().ToString(),
                    ContextId = messageSendParams.Message.ContextId,
                    Parts =
                {
                    new TextPart()
                    {
                        Text = clinicalData ?? string.Empty,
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
    }
}
