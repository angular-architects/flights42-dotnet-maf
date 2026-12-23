using Flights42.AiServer.Hotels;
using Flights42.AiServer.Prompts;
using Microsoft.Agents.AI;
using Microsoft.Agents.AI.Hosting;
using Microsoft.Extensions.AI;

namespace Flights42.AiServer.Agents;

public static class HotelAgent
{
    public const string Name = "hotelAgent";

    public static void AddHotelAgent(this IHostApplicationBuilder builder)
    {
        builder.AddAIAgent(Name, (sp, name) =>
            sp.GetRequiredService<IChatClient>()
                .AsAIAgent(
                    name: name,
                    description: "Searches hotels in a city and returns the hotel options (id, name, stars, imageUrl, city).",
                    instructions: Prompt.Load("hotel-agent"),
                    tools: [AIFunctionFactory.Create(HotelTools.FindHotels, "findHotels")])
                .AsBuilder()
                .UseLogging()
                .Build(sp));
    }
}
