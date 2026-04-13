namespace MSListF.Commands.Column.CreateColumn
{
    public class CreateColumnResult
    {
        public int ColumnId { get; set; }
        public string Name { get; set; } = default!;
        public string ColumnType { get; set; } = default!;
        public int DisplayOrder { get; set; }
    }
}
