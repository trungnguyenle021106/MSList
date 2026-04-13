namespace MSListF.Commands.Rule.CreateRule
{
    public class CreateRuleResult
    {
        public int RuleId { get; set; }
        public string Name { get; set; } = default!;
        public bool IsActive { get; set; }
    }
}
