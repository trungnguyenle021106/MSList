namespace MSListF.Commands.View.CreateView
{
    public class CreateViewResult
    {
        public int ViewId { get; set; }
        public string Name { get; set; } = default!;
        public string ViewType { get; set; } = default!;
        public bool IsPublic { get; set; }
    }
}
