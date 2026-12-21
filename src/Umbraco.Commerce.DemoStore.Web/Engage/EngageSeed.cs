using System.Text.Json;
using Microsoft.Data.SqlClient;
using Umbraco.Engage.Infrastructure.Personalization;
using Umbraco.Engage.Infrastructure.Personalization.ContentScoring;
using Umbraco.Engage.Infrastructure.Personalization.CustomerJourney;
using Umbraco.Engage.Infrastructure.Personalization.Personas;
using Umbraco.Engage.Infrastructure.Personalization.Segments;
using Umbraco.Engage.Infrastructure.Personalization.Segments.Rules;
using Umbraco.Engage.Infrastructure.Personalization.Segments.Rules.CustomerJourney;
using Umbraco.Engage.Infrastructure.Personalization.Segments.Rules.Persona;

namespace Umbraco.Commerce.DemoStore;

internal static class EngageSeed
{
    private record Profiles(Group Personas, Group Journey);
    private record Group(Guid Key, string Title, string Description, int MinimumParticipationScoreThreshold,
        int MinimumDeviation, Item[] Items);
    private record Item(Guid Key, string Title, string Description, string Color,
        Guid SegmentKey, string SegmentName, Guid RuleKey);

    public static void Apply(IServiceProvider services, IConfiguration configuration)
    {
        var folder = Path.Combine(AppContext.BaseDirectory, "Engage");
        var profiles = JsonSerializer.Deserialize<Profiles>(File.ReadAllText(Path.Combine(folder, "Profiles.json")))!;
        var items = profiles.Personas.Items.Concat(profiles.Journey.Items).ToArray();
        var lines = File.ReadAllLines(Path.Combine(folder, "Scores.csv"));
        if (!lines[0].Split(',').SequenceEqual(items.Select(i => i.Title).Prepend("ContentKey")))
        {
            throw new InvalidDataException("Score columns must match the personas and journey stages in Profiles.json.");
        }

        var scores = lines.Skip(1).Select(line => line.Split(','))
            .ToDictionary(row => Guid.Parse(row[0]), row => row.Skip(1).Select(int.Parse).ToArray());
        if (scores.Values.Any(row => row.Length != items.Length || row.Any(value => value < 0)))
        {
            throw new InvalidDataException("Each document must have a nonnegative score for every profile column.");
        }

        // Document IDs, backoffice users and Engage rule targets are local to the destination.
        using var db = new SqlConnection(configuration.GetConnectionString("umbracoDbDSN"));
        db.Open();
        using var check = new SqlCommand("""
            SELECT [key] FROM umbracoUser WHERE id = -1
            AND OBJECT_ID('umbracoEngagePersonalizationContentScoringPersona') IS NOT NULL
            """, db);
        if (check.ExecuteScalar() is not Guid admin)
        {
            throw new InvalidOperationException("Start the site normally to finish Engage migrations before seeding.");
        }

        var nodes = new Dictionary<Guid, int>();
        using (var reader = new SqlCommand("""
            SELECT n.uniqueId, n.id FROM umbracoNode n
            JOIN umbracoDocument d ON n.id = d.nodeId WHERE n.trashed = 0
            """, db).ExecuteReader())
        {
            while (reader.Read())
            {
                nodes.Add(reader.GetGuid(0), reader.GetInt32(1));
            }
        }

        var matched = scores.Keys.Intersect(nodes.Keys).ToArray();
        Console.WriteLine($"Blendid Engage: {matched.Length}/{scores.Count} document keys matched, {scores.Count - matched.Length} missing.");
        if (matched.Length == 0)
        {
            throw new InvalidOperationException("Import the Blendid content with its original GUIDs before seeding Engage.");
        }

        var people = services.GetRequiredService<IPersonaGroupRepository>();
        var journeys = services.GetRequiredService<ICustomerJourneyGroupRepository>();
        var segments = services.GetRequiredService<ISegmentRepository>();
        var personaScores = services.GetRequiredService<IContentScoringPersonaRepository>();
        var journeyScores = services.GetRequiredService<IContentScoringCustomerJourneyStepRepository>();
        var now = DateTime.UtcNow;
        var p = profiles.Personas;
        var j = profiles.Journey;
        if (people.Get(p.Key) == null)
        {
            people.Save(new PersonaGroup
            {
                Key = p.Key, Title = p.Title, Description = p.Description, CreatedByUmbracoUserKey = admin,
                MinimumParticipationScoreThreshold = p.MinimumParticipationScoreThreshold,
                MinimumDeviation = p.MinimumDeviation, MinimumDeviationType = MinimumDeviationType.Absolute,
                Personas = p.Items.Select(i => new Persona
                {
                    Key = i.Key, Title = i.Title, Description = i.Description, Color = i.Color,
                    Created = now, CreatedByUmbracoUserKey = admin
                }).ToList()
            });
        }
        if (journeys.Get(j.Key) == null)
        {
            journeys.Save(new CustomerJourneyGroup
            {
                Key = j.Key, Title = j.Title, Description = j.Description, CreatedByUmbracoUserKey = admin,
                MinimumParticipationScoreThreshold = j.MinimumParticipationScoreThreshold,
                MinimumDeviation = j.MinimumDeviation, MinimumDeviationType = MinimumDeviationType.Absolute,
                Steps = j.Items.Select(i => new CustomerJourneyStep
                {
                    Key = i.Key, Title = i.Title, Description = i.Description, Color = i.Color,
                    Created = now, CreatedByUmbracoUserKey = admin
                }).ToList()
            });
        }

        var personas = people.Get(p.Key)!.Personas.ToDictionary(x => x.Key);
        var stages = journeys.Get(j.Key)!.Steps.ToDictionary(x => x.Key);
        var existingPeople = personaScores.GetAll().Select(x => (x.NodeId, x.Persona?.Id)).ToHashSet();
        var existingStages = journeyScores.GetAll().Select(x => (x.NodeId, x.CustomerJourneyStep?.Id)).ToHashSet();
        var newPeople = new List<ContentScoringPersona>();
        var newStages = new List<ContentScoringCustomerJourneyStep>();
        foreach (var (index, item) in items.Index())
        {
            ISegmentRule rule;
            if (index < p.Items.Length)
            {
                var persona = personas[item.Key];
                var config = new PersonaSegmentRuleConfig { Personas = [persona.Id] };
                rule = new PersonaSegmentRule(0, item.RuleKey, 0, "Persona", JsonSerializer.Serialize(config), false, now, null, config);
                foreach (var key in matched)
                {
                    var score = scores[key][index];
                    if (score > 0 && !existingPeople.Contains((nodes[key], persona.Id)))
                    {
                        newPeople.Add(new() { NodeId = nodes[key], Persona = persona, Score = score });
                    }
                }
            }
            else
            {
                var stage = stages[item.Key];
                var config = new CustomerJourneySegmentRuleConfig { CustomerJourneySteps = [stage.Id] };
                rule = new CustomerJourneySegmentRule(0, item.RuleKey, 0, "CustomerJourney", JsonSerializer.Serialize(config), false, now, null, config);
                foreach (var key in matched)
                {
                    var score = scores[key][index];
                    if (score > 0 && !existingStages.Contains((nodes[key], stage.Id)))
                    {
                        newStages.Add(new() { NodeId = nodes[key], CustomerJourneyStep = stage, Score = score });
                    }
                }
            }

            if (segments.GetById(item.SegmentKey) == null)
            {
                segments.Save(new Segment(0, item.SegmentKey, item.SegmentName, item.Description, now, admin,
                    null, null, null, false, index, 0, [rule]));
            }
        }

        if (newPeople.Count > 0)
        {
            personaScores.Save(newPeople);
        }
        if (newStages.Count > 0)
        {
            journeyScores.Save(newStages);
        }
        Console.WriteLine($"Added {newPeople.Count} persona scores and {newStages.Count} journey scores.");
    }
}
