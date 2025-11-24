csharp ..\HealthService\Controllers\AgentController.cs
#pragma warning disable SKEXP0110
using HealthAgent.Services.Agents.Clinical;
using HealthAgent.Services.Agents.Proxies;
using A2A;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using Microsoft.SemanticKernel;
using Microsoft.SemanticKernel.Agents.Orchestration;
using Microsoft.SemanticKernel.Agents.Orchestration.Handoff;
using Microsoft.SemanticKernel.Agents.Runtime.InProcess;
using System.Threading;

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
            [FromServices] A2A.ITaskManager taskManager,
            [FromServices] Func<string, string, A2AHttpProxyAgent> proxyFactory, // <- inject proxy factory
            CancellationToken cancellationToken)
        {
            // Option 1: Use in-process ChatCompletionAgent (agents attached to shared TaskManager at startup)
            var clinicalChatAgent = clinicalAgent.CreateAgent(kernel);

            // Option 2: Use HTTP proxy agent to call the A2A endpoint (cross-process or remote coordination)
            // Example: create a proxy for the ClinicalAgent A2A endpoint
            var baseUrl = $"{Request.Scheme}://{Request.Host}/ClinicalAgent"; // or use configuration for full URL
            var clinicalProxyAgent = proxyFactory(baseUrl, "ClinicalAgent");
            var clinicalProxyChatAgent = clinicalProxyAgent.CreateProxyAgent(
                description: "Clinical agent (via A2A HTTP)",
                instructions: "Provide clinical data and insights via A2A HTTP endpoint.");

            // Build handoffs: you can mix in-process and proxy agents
            var handoffs = OrchestrationHandoffs.StartWith(clinicalChatAgent);
            // Or use the proxy agent:
            // var handoffs = OrchestrationHandoffs.StartWith(clinicalProxyChatAgent);

            // If you have other agents, add them:
            // var narrativeAgent = app.Services.GetRequiredService<NarrativeAgent>();
            // var narrativeChatAgent = narrativeAgent.CreateAgent(kernel);
            // handoffs = handoffs.Add(narrativeChatAgent);

            // Create orchestration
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