using System.Text.Json;

namespace MSListF.Commands.Rule.CreateRule;

public enum RuleTriggerType
{
    ItemModified,
    ItemCreated,
    ItemDeleted,
    DateApproaches
}

public class RuleConditionDto
{
    public string ColumnInternalName { get; set; } = default!;
    public string Operator { get; set; } = default!; // Equals, NotEquals, Contains, IsEmpty...
    public string? Value { get; set; }
}

public class RuleActionDto
{
    public string Type { get; set; } = "SendEmail";
    public List<string> Recipients { get; set; } = new(); // email addresses
    public string? CustomMessage { get; set; }
}

public class RuleDateTriggerDto
{
    public int DaysBefore { get; set; }   // số ngày trước date column
}

public class CreateRuleCommand
{
    public int ListId { get; set; }
    public int CreatedBy { get; set; }
    public string Name { get; set; } = default!;

    public RuleTriggerType TriggerType { get; set; }

    // Bắt buộc với ItemModified và DateApproaches
    public int? TriggerColumnId { get; set; }

    // Bắt buộc với DateApproaches
    public RuleDateTriggerDto? TriggerDate { get; set; }

    // Optional với ItemModified và ItemCreated, không dùng với ItemDeleted
    public List<RuleConditionDto> Conditions { get; set; } = new();

    // Bắt buộc — ít nhất 1 action
    public List<RuleActionDto> Actions { get; set; } = new();
}