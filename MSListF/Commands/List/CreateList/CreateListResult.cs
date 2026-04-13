namespace MSListF.Commands.List.CreateList
{
    public class CreateListResult
    {
        public int ListId { get; set; }
        public int DefaultViewId { get; set; }
        public int DynamicFormId { get; set; }
        public List<int> ColumnIds { get; set; } = new();
        public List<int> ListItemIds { get; set; } = new();
    }

}
