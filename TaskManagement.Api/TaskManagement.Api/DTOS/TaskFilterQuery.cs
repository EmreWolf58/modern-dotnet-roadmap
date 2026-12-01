namespace TaskManagement.Api.DTOS
{
    public class TaskFilterQuery
    {
        public string? Search { get; set; }
        public bool? Completed { get; set; }
        public int? UserId { get; set; }
        public string SortBy { get; set; } = "id";
        public bool Descending { get; set; } = false;
    }
}
