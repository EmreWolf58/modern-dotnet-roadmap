using TaskManagement.Api.Model.TaskModels;

namespace TaskManagement.Api.Model
{
    public class User
    {
        public int Id { get; set; }
        public string Username { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public virtual ICollection<TaskModel> Tasks { get; set; } = new List<TaskModel>();
        public virtual UserProfile? Profile { get; set; }
    }
}
