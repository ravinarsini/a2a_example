#pragma warning disable SKEXP0110
using HealthAgent.Services.Agents.Clinical;
using HealthAgent.Services.Agents.Proxies;
using Microsoft.AspNetCore.Mvc;
using Microsoft.SemanticKernel;
using Microsoft.SemanticKernel.Agents;
using Microsoft.SemanticKernel.Agents.Orchestration.Handoff;
using Microsoft.SemanticKernel.Agents.Runtime.InProcess;

namespace HealthService.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class AgentController : ControllerBase
    {
        private readonly ILogger<AgentController> _logger;
        public AgentController(ILogger<AgentController> logger) => _logger = logger;

        [HttpPost, Route("execute-handoff-orchestration")]
        public async Task<IActionResult> ExecuteHandoffAsync(
            [FromBody] string request,
            [FromServices] Kernel kernel,
            [FromServices] ClinicalAgent clinicalAgent,
            CancellationToken cancellationToken)
        {
            var baseUrl = $"{Request.Scheme}://{Request.Host}/ClinicalAgent"; // or use configuration for full URL
            var clinicalProxyAgent = new A2AHttpProxyAgent(null, baseUrl, "ClinicalAgent");
            var clinicalProxyChatAgent = clinicalProxyAgent.CreateProxyAgent(
                description: "Clinical agent (via A2A HTTP)",
                instructions: "Provide clinical data and insights via A2A HTTP endpoint.");

            // If you have other agent implementations, resolve them from DI and create their chat agents:
            // var triageChatAgent = triageAgent.CreateAgent(kernel);
            // var statusChatAgent = statusAgent.CreateAgent(kernel);
            // For now we'll demonstrate with only the clinical agent as the starter.

            // Build handoffs: start with clinical agent and add others as you resolve them.
            var handoffs = OrchestrationHandoffs.StartWith(clinicalProxyChatAgent).Add();
            // Example of adding additional agents (uncomment/replace when available):
            // handoffs = handoffs.Add(triageChatAgent, statusChatAgent, returnChatAgent, refundChatAgent);

            // Create orchestration that hands off between agents. Use the same "starter" agent as the orchestrator agent.
            var orchestration = new HandoffOrchestration<string, OrchestratorAgentResponseModel>(handoffs, clinicalChatAgent);

            // Run orchestration in an in-process runtime
            var runtime = new InProcessRuntime();
            await runtime.StartAsync(cancellationToken);

            var result = await orchestration.InvokeAsync(request, runtime, cancellationToken);
            var output = await result.GetValueAsync(TimeSpan.FromSeconds(300));

            await runtime.RunUntilIdleAsync();
            return Ok(output);
        }
    }
}
#pragma warning restore SKEXP0110