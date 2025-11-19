namespace A2A.Host;

/// <summary>
/// Classifies user prompts to determine which agent should handle the request.
/// </summary>
public static class AgentRouter
{
    private static readonly HashSet<string> HealthKeywords = new(StringComparer.OrdinalIgnoreCase)
    {
        // Health metrics
        "bmi", "body mass index", "weight", "height", "overweight", "underweight", "obese", "calories",
        
        // Nutrition and diet
        "calorie", "calories", "nutrition", "diet", "food", "eat", "eating", "meal", "breakfast",
        "lunch", "dinner", "snack", "protein", "carbs", "carbohydrates", "fat", "fiber",
        
        // Fitness and exercise
        "exercise", "workout", "fitness", "gym", "running", "jogging", "walking", "yoga",
        "stretching", "cardio", "strength", "training", "muscle",
        
        // Health conditions
        "health", "healthy", "wellness", "medical", "doctor", "hospital", "sick", "illness",
        "disease", "symptom", "pain", "ache", "fever", "cold", "flu",
        
        // Lifestyle
        "sleep", "sleeping", "insomnia", "rest", "stress", "anxiety", "depression", "mental health",
        "water", "hydration", "drink", "drinking",
        
        // Vital signs
        "blood pressure", "heart rate", "pulse", "temperature", "cholesterol"
    };

    private static readonly HashSet<string> TravelKeywords = new(StringComparer.OrdinalIgnoreCase)
    {
        // Travel planning
        "trip", "travel", "vacation", "holiday", "tour", "journey", "visit", "visiting",
        "destination", "itinerary", "plan", "planning",
        
        // Places
        "city", "country", "continent", "paris", "london", "tokyo", "dublin", "rome",
        "new york", "beach", "mountain", "island", "resort",
        
        // Activities
        "sightseeing", "tourist", "attraction", "museum", "landmark", "monument", "temple",
        "church", "palace", "castle", "park", "garden",
        
        // Accommodation and transport
        "hotel", "hostel", "flight", "airline", "airport", "train", "bus", "taxi", "rental car",
        "accommodation", "booking", "reservation",
        
        // Dining and entertainment
        "restaurant", "cafe", "bar", "pub", "nightlife", "shopping", "market", "bazaar",
        
        // Currency and budget
        "currency", "exchange", "exchange rate", "dollar", "euro", "pound", "yen", "won",
        "budget", "cost", "price", "expensive", "cheap", "affordable",
        
        // Travel essentials
        "passport", "visa", "luggage", "baggage", "ticket", "guide", "map"
    };

    /// <summary>
    /// Determines which agent should handle the given prompt.
    /// </summary>
    /// <param name="prompt">The user's input prompt</param>
    /// <returns>The agent type: "health", "travel", or "unknown"</returns>
    public static string ClassifyPrompt(string prompt)
    {
        if (string.IsNullOrWhiteSpace(prompt))
        {
            return "unknown";
        }

        var lowerPrompt = prompt.ToLowerInvariant();
        int healthScore = 0;
        int travelScore = 0;

        // Count keyword matches
        foreach (var keyword in HealthKeywords)
        {
            if (lowerPrompt.Contains(keyword))
            {
                healthScore++;
            }
        }

        foreach (var keyword in TravelKeywords)
        {
            if (lowerPrompt.Contains(keyword))
            {
                travelScore++;
            }
        }

        // Determine the winner
        if (healthScore > travelScore)
        {
            return "health";
        }
        else if (travelScore > healthScore)
        {
            return "travel";
        }
        else if (healthScore > 0 && travelScore > 0)
        {
            // If both have matches, use context clues
            return DetermineByContext(lowerPrompt);
        }
        
        return "unknown";
    }

    /// <summary>
    /// Gets the agent URL based on the classification.
    /// </summary>
    /// <param name="agentType">The agent type: "health" or "travel"</param>
    /// <param name="healthAgentUrl">The health agent URL (default: http://localhost:5001/healthagent)</param>
    /// <param name="travelAgentUrl">The travel agent URL (default: http://localhost:5000/travelagent)</param>
    /// <returns>The appropriate agent URL</returns>
    public static string GetAgentUrl(string agentType, 
        string healthAgentUrl = "http://localhost:5001/healthagent",
        string travelAgentUrl = "http://localhost:5000/travelagent")
    {
        return agentType.ToLowerInvariant() switch
        {
            "health" => healthAgentUrl,
            "travel" => travelAgentUrl,
            _ => travelAgentUrl // Default to travel agent
        };
    }

    private static string DetermineByContext(string lowerPrompt)
    {
        // Health-specific patterns
        if (lowerPrompt.Contains("calculate") && (lowerPrompt.Contains("bmi") || 
            lowerPrompt.Contains("calorie") || lowerPrompt.Contains("water")))
        {
            return "health";
        }

        // Travel-specific patterns
        if (lowerPrompt.Contains("plan") && (lowerPrompt.Contains("trip") || 
            lowerPrompt.Contains("travel") || lowerPrompt.Contains("visit")))
        {
            return "travel";
        }

        if (lowerPrompt.Contains("recommend") && lowerPrompt.Contains("restaurant"))
        {
            return "travel";
        }

        // When in doubt, prefer travel agent (original behavior)
        return "travel";
    }

    /// <summary>
    /// Gets a user-friendly description of what each agent can do.
    /// </summary>
    public static string GetAgentCapabilities()
    {
        return @"
Available Agents:

?? HEALTH AGENT (http://localhost:5001/healthagent)
   - Calculate BMI (Body Mass Index)
   - Estimate daily calorie needs
   - Recommend water intake
   - Provide health and wellness tips
   - Nutrition guidance
   - Fitness advice
   Example: 'Calculate my BMI for 70kg and 175cm'

?? TRAVEL AGENT (http://localhost:5000/travelagent)
   - Plan trips and itineraries
   - Get currency exchange rates
   - Restaurant recommendations
   - Sightseeing suggestions
   - Travel budgeting
   Example: 'Plan a 3-day trip to Paris'

The CLI will automatically detect which agent to use based on your question.
";
    }
}
