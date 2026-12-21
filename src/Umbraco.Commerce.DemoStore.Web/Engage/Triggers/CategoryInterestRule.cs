using Umbraco.Engage.Infrastructure.Personalization.PersonalizationProfile;
using Umbraco.Engage.Infrastructure.Personalization.Segments.Rules;

namespace Umbraco.Commerce.DemoStore;

internal sealed record CategoryInterestConfig(Guid[] CategoryIds, int MinimumOccurrences, int Days);

internal sealed class CategoryInterestRuleFactory(TriggerStore store)
    : SegmentRuleFactory<CategoryInterestRule, CategoryInterestConfig>
{
    public override string RuleType => "RelewiseCategoryInterest";

    protected override CategoryInterestRule CreateRuleInstance(long id, Guid key, long segmentId, string ruleType,
        string config, bool isNegation, DateTime created, DateTime? updated, CategoryInterestConfig typedConfig) =>
        new(id, key, segmentId, ruleType, config, isNegation, created, updated, typedConfig, store);
}

internal sealed class CategoryInterestRule(long id, Guid key, long segmentId, string type, string config,
    bool negation, DateTime created, DateTime? updated, CategoryInterestConfig settings, TriggerStore store)
    : BaseSegmentRule<CategoryInterestConfig>(id, key, segmentId, type, config, negation, created, updated, settings)
{
    public override SegmentRuleValidationMode ValidationMode => SegmentRuleValidationMode.Always;

    public override bool IsSatisfied(IPersonalizationProfile context)
    {
        if (TypedConfig.CategoryIds is not { Length: > 0 } || TypedConfig.Days is < 1 or > 90 ||
            TypedConfig.MinimumOccurrences < 1)
        {
            return false;
        }
        var cutoff = DateTime.UtcNow.AddDays(-TypedConfig.Days);
        return store.Read(context.Profile.VisitorExternalId)
            .Where(i => i.ReceivedUtc >= cutoff && TypedConfig.CategoryIds.Contains(i.Category))
            .GroupBy(i => i.Category)
            .Any(group => group.Count() >= TypedConfig.MinimumOccurrences);
    }
}
