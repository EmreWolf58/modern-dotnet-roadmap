namespace TaskManagement.Application.DTOs
{
    public class TaskFilterQuery
    {
        public string? Search { get; set; }
        public bool? Completed { get; set; }
        public int? UserId { get; set; }
        public string SortBy { get; set; } = "id";
        public bool Descending { get; set; } = false;

        //pagination
        public int Page { get; set; } = 1;
        public int PageSize { get; set; } = 10;
    }
}
