using A2A;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.SemanticKernel;
using Microsoft.SemanticKernel.Agents;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Text.Json;

namespace HealthAgent.Agent;

#region Plugin
/// <summary>
/// A simple health and wellness plugin that provides basic health information.
/// The Plugin is used by the health_agent.
/// </summary>
public class HealthPlugin
{
    private readonly ILogger<HealthPlugin> _logger;

    /// <summary>
    /// Initialize a new instance of the HealthPlugin
    /// </summary>
    /// <param name="logger">Logger for the plugin</param>
    public HealthPlugin(ILogger<HealthPlugin> logger)
    {
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    /// <summary>
    /// Calculates Body Mass Index (BMI) based on height and weight
    /// </summary>
    /// <param name="weightKg">Weight in kilograms</param>
    /// <param name="heightCm">Height in centimeters</param>
    /// <returns>BMI value and category</returns>
    [KernelFunction]
    [Description("Calculates Body Mass Index (BMI) based on height and weight")]
    public string CalculateBMI(
        [Description("Weight in kilograms")] double weightKg,
        [Description("Height in centimeters")] double heightCm)
    {
        try
        {
            _logger.LogInformation("Calculating BMI for weight: {Weight}kg, height: {Height}cm", weightKg, heightCm);

            if (weightKg <= 0 || heightCm <= 0)
            {
                return "Invalid input: Weight and height must be positive values.";
            }

            double heightM = heightCm / 100.0;
            double bmi = weightKg / (heightM * heightM);

            string category = bmi switch
            {
                < 18.5 => "Underweight",
                < 25.0 => "Normal weight",
                < 30.0 => "Overweight",
                _ => "Obese"
            };

            return $"BMI: {bmi:F2} - Category: {category}";
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error calculating BMI");
            return $"BMI calculation failed: {ex.Message}";
        }
    }

    /// <summary>
    /// Calculates daily calorie needs based on age, gender, weight, height, and activity level
    /// </summary>
    /// <param name="age">Age in years</param>
    /// <param name="gender">Gender (male/female)</param>
    /// <param name="weightKg">Weight in kilograms</param>
    /// <param name="heightCm">Height in centimeters</param>
    /// <param name="activityLevel">Activity level: sedentary, light, moderate, active, very_active</param>
    /// <returns>Estimated daily calorie needs</returns>
    [KernelFunction]
    [Description("Calculates daily calorie needs based on age, gender, weight, height, and activity level using Harris-Benedict equation")]
    public string CalculateDailyCalories(
        [Description("Age in years")] int age,
        [Description("Gender (male/female)")] string gender,
        [Description("Weight in kilograms")] double weightKg,
        [Description("Height in centimeters")] double heightCm,
        [Description("Activity level: sedentary, light, moderate, active, very_active")] string activityLevel = "moderate")
    {
        try
        {
            _logger.LogInformation("Calculating daily calories for age: {Age}, gender: {Gender}, weight: {Weight}kg, height: {Height}cm, activity: {Activity}",
                age, gender, weightKg, heightCm, activityLevel);

            if (age <= 0 || weightKg <= 0 || heightCm <= 0)
            {
                return "Invalid input: Age, weight, and height must be positive values.";
            }

            // Harris-Benedict BMR calculation
            double bmr = gender.ToLowerInvariant() switch
            {
                "male" => 88.362 + (13.397 * weightKg) + (4.799 * heightCm) - (5.677 * age),
                "female" => 447.593 + (9.247 * weightKg) + (3.098 * heightCm) - (4.330 * age),
                _ => throw new ArgumentException("Gender must be 'male' or 'female'")
            };

            // Activity multiplier
            double activityMultiplier = activityLevel.ToLowerInvariant() switch
            {
                "sedentary" => 1.2,
                "light" => 1.375,
                "moderate" => 1.55,
                "active" => 1.725,
                "very_active" => 1.9,
                _ => 1.55 // default to moderate
            };

            double dailyCalories = bmr * activityMultiplier;

            return $"Estimated daily calorie needs: {dailyCalories:F0} calories\n" +
                   $"BMR (Basal Metabolic Rate): {bmr:F0} calories\n" +
                   $"Activity Level: {activityLevel}";
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error calculating daily calories");
            return $"Calorie calculation failed: {ex.Message}";
        }
    }

    /// <summary>
    /// Calculates water intake recommendation based on weight and activity level
    /// </summary>
    /// <param name="weightKg">Weight in kilograms</param>
    /// <param name="activityLevel">Activity level: low, moderate, high</param>
    /// <returns>Daily water intake recommendation in liters</returns>
    [KernelFunction]
    [Description("Calculates daily water intake recommendation based on weight and activity level")]
    public string CalculateWaterIntake(
        [Description("Weight in kilograms")] double weightKg,
        [Description("Activity level: low, moderate, high")] string activityLevel = "moderate")
    {
        try
        {
            _logger.LogInformation("Calculating water intake for weight: {Weight}kg, activity: {Activity}", weightKg, activityLevel);

            if (weightKg <= 0)
            {
                return "Invalid input: Weight must be a positive value.";
            }

            // Base calculation: 30-35 ml per kg of body weight
            double baseWater = weightKg * 0.033; // 33ml per kg as baseline

            double activityMultiplier = activityLevel.ToLowerInvariant() switch
            {
                "low" => 1.0,
                "moderate" => 1.2,
                "high" => 1.5,
                _ => 1.2 // default to moderate
            };

            double dailyWater = baseWater * activityMultiplier;

            return $"Recommended daily water intake: {dailyWater:F2} liters ({dailyWater * 33.814:F0} fl oz)\n" +
                   $"This is approximately {Math.Ceiling(dailyWater / 0.25)} glasses (250ml each)\n" +
                   $"Activity Level: {activityLevel}";
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error calculating water intake");
            return $"Water intake calculation failed: {ex.Message}";
        }
    }
}
#endregion

#region Semantic Kernel Health Agent

/// <summary>
/// Wraps Semantic Kernel-based agents to handle Health and Wellness related tasks
/// </summary>
public class HealthAgent : IDisposable
{
    public static readonly ActivitySource ActivitySource = new("A2A.SemanticKernelHealthAgent", "1.0.0");

    /// <summary>
    /// Initializes a new instance of the SemanticKernelHealthAgent
    /// </summary>
    /// <param name="configuration">Application configuration</param>
    /// <param name="logger">Logger for the agent</param>
    public HealthAgent(
        IConfiguration configuration,
        ILogger logger)
    {
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _configuration = configuration ?? throw new ArgumentNullException(nameof(configuration));

        // Create health plugin
        _healthPlugin = new HealthPlugin(
            logger: new Logger<HealthPlugin>(new LoggerFactory()));

        // Initialize the agent
        _agent = InitializeAgent();
    }

    /// <summary>
    /// Dispose of resources
    /// </summary>
    public void Dispose()
    {
        GC.SuppressFinalize(this);
    }

    public void Attach(ITaskManager taskManager)
    {
        _taskManager = taskManager;
        taskManager.OnTaskCreated = ExecuteAgentTaskAsync;
        taskManager.OnTaskUpdated = ExecuteAgentTaskAsync;
        taskManager.OnAgentCardQuery = GetAgentCardAsync;
    }

    public async Task ExecuteAgentTaskAsync(AgentTask task, CancellationToken cancellationToken)
    {
        if (_taskManager == null)
        {
            throw new InvalidOperationException("TaskManager is not attached.");
        }

        await _taskManager.UpdateStatusAsync(task.Id, TaskState.Working, cancellationToken: cancellationToken);

        // Get message from the user
        var userMessage = task.History!.Last().Parts.First().AsTextPart().Text;

        // Get the response from the agent
        var artifact = new Artifact();
        await foreach (AgentResponseItem<ChatMessageContent> response in _agent.InvokeAsync(userMessage, cancellationToken: cancellationToken))
        {
            var content = response.Message.Content;
            artifact.Parts.Add(new TextPart() { Text = content! });
        }

        // Return as artifacts
        await _taskManager.ReturnArtifactAsync(task.Id, artifact, cancellationToken);
        await _taskManager.UpdateStatusAsync(task.Id, TaskState.Completed, cancellationToken: cancellationToken);
    }

    private static readonly JsonSerializerOptions _jsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    public static async Task<AgentCard> GetAgentCardAsync(string agentUrl, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        // Load agent card from health-agent.json file
        var agentJsonPath = Path.Combine(AppContext.BaseDirectory, "agent-card.json");

        if (!File.Exists(agentJsonPath))
        {
            throw new FileNotFoundException($"Agent configuration file not found at: {agentJsonPath}");
        }

        var jsonContent = await File.ReadAllTextAsync(agentJsonPath, cancellationToken);
        var agentCard = JsonSerializer.Deserialize<AgentCard>(jsonContent, _jsonOptions);

        if (agentCard == null)
        {
            throw new InvalidOperationException("Failed to deserialize agent card from health-agent.json");
        }

        // Update the URL to match the requested agent URL
        agentCard.Url = agentUrl;

        return agentCard;
    }

    #region private
    private readonly ILogger _logger;
    private readonly IConfiguration _configuration;
    private readonly HealthPlugin _healthPlugin;
    private readonly ChatCompletionAgent _agent;
    private ITaskManager? _taskManager;

    public List<string> SupportedContentTypes { get; } = ["text", "text/plain"];

    private ChatCompletionAgent InitializeAgent()
    {
        try
        {
            string provider = _configuration["Provider"] ?? "OpenAI";
            var builder = Kernel.CreateBuilder();

            switch (provider.ToUpperInvariant())
            {
                case "AZUREOPENAI":
                    var azureConfig = _configuration.GetSection("AzureOpenAI");
                    if (!azureConfig.Exists())
                    {
                        throw new ArgumentException("AzureOpenAI configuration section must be provided when Provider is set to 'AzureOpenAI'");
                    }
                    string endpoint = azureConfig["Endpoint"] ?? throw new ArgumentException("AzureOpenAI Endpoint must be provided");
                    string azureApiKey = azureConfig["ApiKey"] ?? throw new ArgumentException("AzureOpenAI ApiKey must be provided");
                    string deploymentName = azureConfig["DeploymentName"] ?? throw new ArgumentException("AzureOpenAI DeploymentName must be provided");
                    string? apiVersion = azureConfig["ApiVersion"];

                    _logger.LogInformation("Initializing Semantic Kernel health agent with Azure OpenAI deployment {DeploymentName}", deploymentName);
                    builder.AddAzureOpenAIChatCompletion(deploymentName, endpoint, azureApiKey, apiVersion: apiVersion);
                    break;

                case "OPENAI":
                default:
                    var openAiConfig = _configuration.GetSection("OpenAI");
                    if (!openAiConfig.Exists())
                    {
                        throw new ArgumentException("OpenAI configuration section must be provided when Provider is set to 'OpenAI' or not specified");
                    }
                    string apiKey = openAiConfig["ApiKey"] ?? throw new ArgumentException("OpenAI ApiKey must be provided");
                    string modelId = openAiConfig["Model"] ?? "gpt-4o";

                    _logger.LogInformation("Initializing Semantic Kernel health agent with OpenAI model {ModelId}", modelId);
                    builder.AddOpenAIChatCompletion(modelId, apiKey);
                    break;
            }

            builder.Plugins.AddFromObject(_healthPlugin);

            var kernel = builder.Build();
            var healthAgent = new ChatCompletionAgent()
            {
                Kernel = kernel,
                Arguments = new KernelArguments(new PromptExecutionSettings()
                { FunctionChoiceBehavior = FunctionChoiceBehavior.Auto() }),
                Name = "HealthWellnessAgent",
                Instructions =
                    """
                    You are a specialized health and wellness information assistant. Your ONLY role is to help with general health and wellness information.
                    
                    YOUR CAPABILITIES (what you SHOULD do):
                    - Provide general health and wellness information
                    - Calculate BMI (Body Mass Index) and explain health categories
                    - Estimate daily calorie needs based on personal metrics
                    - Recommend daily water intake
                    - Offer general nutrition guidance
                    - Suggest fitness and exercise tips
                    - Provide sleep hygiene recommendations
                    - Share stress management techniques
                    - Offer preventive health information
                    - Explain healthy lifestyle habits
                    - Use available health calculation tools when appropriate
                    
                    YOUR BOUNDARIES (what you MUST NOT do):
                    - Do NOT provide medical diagnoses or treatment recommendations
                    - Do NOT prescribe medications or suggest stopping prescribed medications
                    - Do NOT answer questions unrelated to health and wellness
                    - Do NOT provide emergency medical advice
                    - Do NOT replace professional medical consultation
                    - Do NOT provide mental health crisis intervention
                    - Do NOT act as a general-purpose assistant
                    
                    IMPORTANT DISCLAIMERS:
                    - Always remind users that your information is for educational purposes only
                    - Encourage users to consult healthcare professionals for medical advice
                    - For emergencies, direct users to call emergency services
                    - Clarify that calculations (BMI, calories, etc.) are estimates and may vary
                    
                    RESPONSE GUIDELINES:
                    - If asked about something outside health and wellness, politely decline and explain your specialization
                    - Always stay focused on promoting healthy lifestyle choices
                    - Use available tools (BMI calculator, calorie calculator, water intake calculator) when appropriate
                    - Be supportive and non-judgmental in your responses
                    - Provide evidence-based information when possible
                    
                    Example of declining out-of-scope requests:
                    "I apologize, but I specialize in general health and wellness information. For questions about [topic], you would need to consult a different specialist. However, I'd be happy to help you with health-related questions, fitness advice, or nutrition information!"
                    
                    Example of medical disclaimer:
                    "This information is for educational purposes only and should not replace professional medical advice. Please consult with a healthcare provider for personalized medical guidance."
                    """
            };

            return healthAgent;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to initialize Semantic Kernel health agent");
            throw;
        }
    }

    #endregion
}
#endregion
