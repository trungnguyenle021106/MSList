namespace MSListF.Commands.Item.UpdateItem;

public class UpdateItemResult
{
    public int ItemId { get; set; }
    public DateTime ModifiedAt { get; set; }
    public List<UpdatedValueResult> UpdatedValues { get; set; } = new();
}

public class UpdatedValueResult
{
    public int ColumnId { get; set; }
    public string ValueType { get; set; } = default!;
}