namespace MSListF.Commands.Item.CreateItem
{
    public class CreateItemResult
    {
        public int ItemId { get; set; }
        public List<int> ValueIds { get; set; } = new();
    }
}
