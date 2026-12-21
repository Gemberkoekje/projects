namespace Zeef.application.Commands;

/// <summary>Checks and stores the rule set; the lists are trimmed and kept free of doubles.</summary>
public sealed class SaveRulesHandler(IRuleSetStore rules, ILogger<SaveRulesHandler> logger)
{
    private readonly IRuleSetStore rules = rules ?? throw new ArgumentNullException(nameof(rules));
    private readonly ILogger<SaveRulesHandler> logger = logger ?? throw new ArgumentNullException(nameof(logger));

    /// <summary>Handles the command.</summary>
    /// <param name="command">The rules as the page posted them.</param>
    /// <param name="cancellationToken">Cancels the save.</param>
    /// <returns>The stored rules, or what is wrong with them.</returns>
    public Task<Result<RuleSet>> HandleAsync(SaveRules command, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);

        var checkedRules = Check(command);
        return checkedRules.IsValid ? StoreAsync(checkedRules.Value, cancellationToken) : Task.FromResult(checkedRules);
    }

    /// <summary>Turns the command into a rule set, or says what is wrong.</summary>
    internal static Result<RuleSet> Check(SaveRules command)
    {
        var problems = new List<IValidationMessage>();
        if (command.MinimumSeeders is < 0 or > 1000)
        {
            problems.Add(ValidationMessage.Error("Minimaal seeders moet tussen 0 en 1000 liggen."));
        }

        if (command.OrangeFrom < 0)
        {
            problems.Add(ValidationMessage.Error("Oranje vanaf kan niet negatief zijn."));
        }

        if (command.GreenFrom <= command.OrangeFrom)
        {
            problems.Add(ValidationMessage.Error("Groen vanaf moet hoger zijn dan oranje vanaf."));
        }

        if (problems.Count > 0)
        {
            return Result.WithMessages<RuleSet>(problems);
        }

        return new RuleSet
        {
            Tiers = command.Tiers.Where(t => t.Value != IndexerTier.None).ToDictionary(t => t.Key, t => t.Value),
            BlockedWords = Clean(command.BlockedWords),
            Allowlist = Clean(command.Allowlist),
            Blocklist = Clean(command.Blocklist),
            MinimumSeeders = command.MinimumSeeders,
            GreenFrom = command.GreenFrom,
            OrangeFrom = command.OrangeFrom,
        };
    }

    private static string[] Clean(IEnumerable<string> words)
        => [.. words.Select(w => (w ?? string.Empty).Trim()).Where(w => w.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase)];

    private async Task<Result<RuleSet>> StoreAsync(RuleSet ruleSet, CancellationToken cancellationToken)
    {
        await rules.SaveAsync(ruleSet, cancellationToken);
        logger.LogInformation(
            "Rules saved: {Tiers} rated indexers, {Words} blocked words, {Allowed} allowed and {Blocked} blocked uploaders",
            ruleSet.Tiers.Count,
            ruleSet.BlockedWords.Count,
            ruleSet.Allowlist.Count,
            ruleSet.Blocklist.Count);
        return ruleSet;
    }
}
