using TaskManagement.Domain.Common;

namespace TaskManagement.Domain.Entities
{
    public class Comment:BaseEntity
    {
        public string Content { get; set; } = string.Empty;
        public DateTime CreatedDate { get; set; }
        public int TaskId { get; set; }
        public virtual TaskModel Task { get; set; } = null!;
    }
}
