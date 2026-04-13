namespace MSListF.Commands.DynamicForm.UpdateDynamicForm
{
    public class UpdateDynamicFormResult
    {
        public int FormId { get; set; }
        public string? HeaderFormattingJson { get; set; }
        public string? BodyFormattingJson { get; set; }
        public string? FooterFormattingJson { get; set; }
        public DateTime ModifiedAt { get; set; }
    }

}
