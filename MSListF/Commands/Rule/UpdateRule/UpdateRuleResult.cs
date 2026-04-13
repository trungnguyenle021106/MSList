namespace MSListF.Commands.Rule.UpdateRule
{
    public class UpdateRuleResult
    {
        public int RuleId { get; set; }
        public bool IsActive { get; set; }
        public int? TriggerColumnId { get; set; }
        public string? TriggerDateJson { get; set; }
        public string? ConditionsJson { get; set; }
        public string ActionsJson { get; set; } = default!;
    }

}
