using TaskManagement.Domain.Common;

namespace TaskManagement.Domain.Entities
{
    public class User: BaseEntity
    {
        public string Username { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public virtual ICollection<TaskModel> Tasks { get; set; } = new List<TaskModel>();
        public virtual UserProfile? Profile { get; set; }
    }
}
