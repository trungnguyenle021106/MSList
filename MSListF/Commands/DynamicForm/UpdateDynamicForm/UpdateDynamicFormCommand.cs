namespace MSListF.Commands.DynamicForm.UpdateDynamicForm
{
    public class UpdateDynamicFormCommand
    {
        public int FormId { get; set; }
        public int UpdatedBy { get; set; }

        public string? HeaderFormattingJson { get; set; }
        public string? BodyFormattingJson { get; set; }
        public string? FooterFormattingJson { get; set; }
    }
}