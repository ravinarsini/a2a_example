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
