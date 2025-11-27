#pragma warning disable SKEXP0110
using A2A;
using HealthAgent.Services.Agents.Narrative;
using HealthAgent.Services.Contracts;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Microsoft.SemanticKernel;
using Microsoft.SemanticKernel.Agents;
using Microsoft.SemanticKernel.Connectors.OpenAI;
using YamlDotNet.Serialization;
using YamlDotNet.Serialization.NamingConventions;

namespace HealthAgent.Services.Agents
{
    public abstract class AgentBase
    {
        protected IDeserializer deserializer;
        protected readonly Kernel _kernel;
        protected abstract string ConfigPath { get; }
        protected abstract string AgentCardPath { get; }
        protected AgentDefinition AgentDefinition { get; private set; }
        protected virtual KernelArguments Arguments
        {
            get
            {
                return new KernelArguments(
                new OpenAIPromptExecutionSettings()
                {
                    FunctionChoiceBehavior = FunctionChoiceBehavior.Auto()
                });
            }
        }
        protected AgentBase()
        {
            this.deserializer = new DeserializerBuilder()
            .WithNamingConvention(CamelCaseNamingConvention.Instance) // Optional: Adjust for naming convention differences
            .IgnoreUnmatchedProperties()
            .Build();

            using var reader = new StreamReader(ConfigPath);
            AgentDefinition = this.deserializer.Deserialize<AgentDefinition>(reader);
        }
        protected static Kernel CreateKernelWithChatCompletion(string deployment, string endpoint, string
        apiKey)
        {
            var builder = Kernel.CreateBuilder();
            builder.AddAzureOpenAIChatCompletion(
                                                deployment,
                                                endpoint,
                                                apiKey);
            var kernel = builder.Build();
            return kernel;
        }
        protected virtual ChatCompletionAgent CreateChatCompletionAgent(Kernel kernel)
        {
            return new ChatCompletionAgent
            {
                Name = AgentDefinition.Name,
                Description = AgentDefinition.Description ?? string.Empty,
                Instructions = AgentDefinition.Instructions,
                Kernel = kernel,
                Arguments = this.Arguments
            };
        }

        public void Attach(ITaskManager taskManager)
        {
            _taskManager = taskManager;
            _taskManager.OnMessageReceived = ProcessA2AMessageAsync;
            _taskManager.OnAgentCardQuery = GetAgentCardAsync;
        }

        protected virtual async Task<A2AResponse> ProcessA2AMessageAsync(MessageSendParams messageParams, CancellationToken cancellationToken)
        {
            if (_kernel is null)
                throw new InvalidOperationException("Kernel not initialized. Provide Kernel in Attach().");

            var dataPart = messageParams.Message.Parts[0].AsDataPart();
            var payload = dataPart.Data["payload"];
            ICollection<ChatMessageContent> chatMessages = new List<ChatMessageContent>
            {
                new ChatMessageContent
                {
                    Content = payload.GetString() ?? string.Empty
                }
            };

            var skAgent = this.CreateAgent(_kernel);

            // Fix: Await the first result from the IAsyncEnumerable
            AgentResponseItem<ChatMessageContent>? resultItem = null;
            await foreach (var item in skAgent.InvokeAsync(messages: chatMessages, thread: null, options: null, cancellationToken: cancellationToken))
            {
                resultItem = item;
                break; // Only take the first result
            }

            return new AgentMessage()
            {
                Role = MessageRole.Agent,
                MessageId = Guid.NewGuid().ToString(),
                ContextId = messageParams.Message.ContextId,
                Parts =
                {
                    new TextPart { Text = resultItem?.Content?.Content ?? string.Empty }
                }
            };
        }

        protected async Task<AgentCard> GetAgentCardAsync(string agentUrl, CancellationToken cancellationToken)
        {
            if (cancellationToken.IsCancellationRequested)
            {
                return await Task.FromCanceled<AgentCard>(cancellationToken);
            }

            using var reader = new StreamReader(AgentCardPath);
            AgentCard card = this.deserializer.Deserialize<AgentCard>(reader);

            return await Task.FromResult(card);
        }

        public virtual ChatCompletionAgent CreateAgent(Kernel kernel) => CreateChatCompletionAgent(kernel);

        public virtual ChatCompletionAgent CreateAgent(string deployment, string endpoint, string apiKey)
        {
            var kernel = CreateKernelWithChatCompletion(deployment, endpoint, apiKey);
            return CreateChatCompletionAgent(kernel);
        }
    }
}
#pragma warning restore SKEXP0110
