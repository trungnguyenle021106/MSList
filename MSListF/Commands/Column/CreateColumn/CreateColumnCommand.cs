namespace MSListF.Commands.Column.CreateColumn;

public enum ColumnType
{
    Text,
    MultilineText,
    Choice,
    Number,
    DateTime,
    PersonOrGroup,
    YesNo,
    Hyperlink,
    Image,
    Lookup,
    AverageRating
}

// ── Settings DTOs per type ────────────────────────────────────────────────────

public class TextSettingsDto
{
    public int MaxCharacters { get; set; } = 255;
}

public class MultilineTextSettingsDto
{
    public bool UseEnhancedRichText { get; set; } = false;
    public bool AppendChanges { get; set; } = false;
}

public class ChoiceSettingsDto
{
    public List<string> Choices { get; set; } = new();
    public string DisplayStyle { get; set; } = "DropDown"; // DropDown | RadioButtons
    public bool AllowMultiple { get; set; } = false;
    public bool AllowManualInput { get; set; } = false;
}

public class NumberSettingsDto
{
    public string Symbol { get; set; } = "123456";  // 123456 | $ | £ | € | ¥ | % | Custom
    public int DecimalPlaces { get; set; } = 0;      // -1 = Automatic
    public bool UseThousandsSeparator { get; set; } = false;
    public decimal? MinValue { get; set; }
    public decimal? MaxValue { get; set; }
}

public class DateTimeSettingsDto
{
    public bool IncludeTime { get; set; } = false;
    public bool FriendlyFormat { get; set; } = false;
}

public class PersonOrGroupSettingsDto
{
    public bool AllowGroups { get; set; } = false;
    public bool AllowMultiple { get; set; } = false;
    public bool ShowProfilePhotos { get; set; } = false;
}

public class LookupSettingsDto
{
    public int SourceListId { get; set; }
    public string SourceColumnName { get; set; } = default!;
    public bool AllowMultiple { get; set; } = false;
    public List<string> AdditionalColumns { get; set; } = new();
}

// ── Command ───────────────────────────────────────────────────────────────────

public class CreateColumnCommand
{
    public int ListId { get; set; }
    public int CreatedBy { get; set; }

    public string Name { get; set; } = default!;
    public string? Description { get; set; }
    public ColumnType ColumnType { get; set; }
    public int DisplayOrder { get; set; }

    public bool IsRequired { get; set; }
    public bool IsUnique { get; set; }

    public string? DefaultValueJson { get; set; }
    public string? ValidationJson { get; set; }
    public string? FormulaJson { get; set; }

    // Chỉ 1 trong các settings được dùng tùy ColumnType
    public TextSettingsDto? TextSettings { get; set; }
    public MultilineTextSettingsDto? MultilineTextSettings { get; set; }
    public ChoiceSettingsDto? ChoiceSettings { get; set; }
    public NumberSettingsDto? NumberSettings { get; set; }
    public DateTimeSettingsDto? DateTimeSettings { get; set; }
    public PersonOrGroupSettingsDto? PersonOrGroupSettings { get; set; }
    public LookupSettingsDto? LookupSettings { get; set; }
}