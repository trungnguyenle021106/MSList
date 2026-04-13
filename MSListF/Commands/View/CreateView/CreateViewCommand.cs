namespace MSListF.Commands.View.CreateView;

public enum ViewType
{
    List,
    Calendar,
    Gallery,
    Board
}

public enum CalendarLayout
{
    Month,
    Week,
    WorkWeek,
    Day
}

public class CalendarConfigDto
{
    public CalendarLayout DefaultLayout { get; set; } = CalendarLayout.Month;
    public int StartDateColumnId { get; set; }  // bắt buộc
    public int EndDateColumnId { get; set; }    // bắt buộc
    public int? TitleColumnId { get; set; }
    public int? SubheadingColumnId { get; set; }
}

public class BoardConfigDto
{
    public int GroupByColumnId { get; set; }    // bắt buộc
}

public class CreateViewCommand
{
    public int ListId { get; set; }
    public int CreatedBy { get; set; }
    public string Name { get; set; } = default!;
    public ViewType ViewType { get; set; }
    public bool IsPublic { get; set; }

    // Chỉ dùng khi ViewType = Calendar
    public CalendarConfigDto? CalendarConfig { get; set; }

    // Chỉ dùng khi ViewType = Board
    public BoardConfigDto? BoardConfig { get; set; }
}
