namespace TaskManagement.Application.DTOs
{
    // Task'ın ilişkili verileriyle birlikte
    // dışarıya dönülmesini sağlayan DTO.
    public class TaskDetailDto : TaskDto
    {
        public int UserId { get; set; }
        public TaskUserDto? User { get; set; }
        public List<TaskCommentDto> Comments { get; set; } = new List<TaskCommentDto>();
        public List<TaskTagDto> Tags { get; set; } = new List<TaskTagDto>();
    }

    // Task'ın sahibi olan kullanıcının bilgileri.
    public class TaskUserDto
    {
        public int Id { get; set; }
        public string Username { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
    }

    // Task'a ait yorum bilgileri.
    public class TaskCommentDto
    {
        public int Id { get; set; }
        public string Content { get; set; } = string.Empty;
        public DateTime CreatedDate { get; set; }
    }

    // Task'a ait etiket bilgileri.
    public class TaskTagDto
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
    }
}
