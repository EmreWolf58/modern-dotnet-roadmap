using TaskManagement.Domain.Common;

namespace TaskManagement.Domain.Entities
{
    public class Tag: BaseEntity
    {
        public string Name { get; set; } = string.Empty;
        public virtual ICollection<TaskModel> Tasks { get; set; } = new List<TaskModel>();
    }
}
