using A2A;
using Microsoft.SemanticKernel;
using Microsoft.SemanticKernel.Agents;
using Microsoft.SemanticKernel.ChatCompletion;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace HealthAgent.Services.Agents.Proxies
{
    public class A2AHttpProxyAgent
    {
        private readonly HttpClient _httpClient;
        private readonly string _agentBaseUrl;
        private readonly string _agentName;

        public A2AHttpProxyAgent(HttpClient httpClient, string agentBaseUrl, string agentName)
        {
            _httpClient = httpClient;
            _agentBaseUrl = agentBaseUrl.TrimEnd('/');
            _agentName = agentName;
        }

        /// <summary>
        /// Creates a ChatCompletionAgent that proxies requests to the A2A HTTP endpoint.
        /// </summary>
        public ChatCompletionAgent CreateProxyAgent(string description, string instructions)
        {
            // Create a minimal kernel with a custom IChatCompletionService that forwards to the A2A endpoint.
            var builder = Kernel.CreateBuilder();
            builder.Services.AddSingleton<IChatCompletionService>(sp => new A2AProxyChatCompletionService(_httpClient, _agentBaseUrl, _agentName));
            var kernel = builder.Build();

            return new ChatCompletionAgent
            {
                Name = _agentName,
                Description = description,
                Instructions = instructions,
                Kernel = kernel
            };
        }

        // Custom IChatCompletionService that forwards chat completions to the A2A HTTP endpoint.
        private class A2AProxyChatCompletionService : IChatCompletionService
        {
            private readonly HttpClient _httpClient;
            private readonly string _agentBaseUrl;
            private readonly string _agentName;

            public A2AProxyChatCompletionService(HttpClient httpClient, string agentBaseUrl, string agentName)
            {
                _httpClient = httpClient;
                _agentBaseUrl = agentBaseUrl;
                _agentName = agentName;
            }

            public IReadOnlyDictionary<string, object?> Attributes => new Dictionary<string, object?>();

            public async Task<IReadOnlyList<ChatMessageContent>> GetChatMessageContentsAsync(
                ChatHistory chatHistory,
                PromptExecutionSettings? executionSettings = null,
                Kernel? kernel = null,
                CancellationToken cancellationToken = default)
            {
                // Build the A2A message payload from the chat history
                var lastMessage = chatHistory.Count > 0 ? chatHistory[^1].Content : string.Empty;

                var messageSendParams = new MessageSendParams
                {
                    Message = new AgentMessage
                    {
                        Role = MessageRole.User,
                        MessageId = Guid.NewGuid().ToString(),
                        ContextId = Guid.NewGuid().ToString(),
                        Parts = new List<MessagePart>
                        {
                            new DataPart
                            {
                                Data = new Dictionary<string, object>
                                {
                                    ["payload"] = JsonSerializer.Serialize(new { prompt = lastMessage })
                                }
                            }
                        }
                    }
                };

                // POST to the A2A endpoint
                var url = _agentBaseUrl; // e.g., /ClinicalAgent or full URL
                var response = await _httpClient.PostAsJsonAsync(url, messageSendParams, cancellationToken);
                response.EnsureSuccessStatusCode();

                var a2aResponse = await response.Content.ReadFromJsonAsync<AgentMessage>(cancellationToken);
                var textPart = a2aResponse?.Parts?.FirstOrDefault()?.AsTextPart();
                var responseText = textPart?.Text ?? string.Empty;

                return new List<ChatMessageContent>
                {
                    new ChatMessageContent(AuthorRole.Assistant, responseText)
                };
            }

            public IAsyncEnumerable<StreamingChatMessageContent> GetStreamingChatMessageContentsAsync(
                ChatHistory chatHistory,
                PromptExecutionSettings? executionSettings = null,
                Kernel? kernel = null,
                CancellationToken cancellationToken = default)
            {
                throw new NotSupportedException("Streaming not supported for A2A HTTP proxy.");
            }
        }
    }
}