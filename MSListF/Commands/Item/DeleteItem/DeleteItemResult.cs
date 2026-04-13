namespace MSListF.Commands.Item.DeleteItem
{
    public class DeleteItemResult
    {
        /// <summary>ID của item vừa bị xóa.</summary>
        public int ItemId { get; set; }

        /// <summary>ID của list chứa item đó.</summary>
        public int ListId { get; set; }
    }
}
