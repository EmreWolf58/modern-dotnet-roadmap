using TaskManagement.Domain.Common;
using TaskManagement.Domain.ValueObjects;
using TaskManagement.Domain.Exceptions;

namespace TaskManagement.Domain.Entities
{
    public class TaskModel: BaseEntity
    {
        public string Title { get; private set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public bool IsCompleted { get; private set; }
        public DateTime CreatedDate { get; set; }
        public bool IsDeleted { get; set; }
        public DateTime? DeletedDate { get; set; }
        public int Priority { get; set; }
        public int UserId { get; private set; }
        public virtual User User { get; set; } = null!; // İlişkili kullanıcıyı temsil eder.
        public virtual ICollection<Comment> Comments { get; set; } = new List<Comment>();  // Göreve ait yorumları temsil eder.
        public virtual ICollection<Tag> Tags { get; set; } = new List<Tag>();  // Göreve ait etiketleri temsil eder.

        public byte[] RowVersion { get; set; } = null!; // Kaydın versiyon bilgisini tutar.
        //Bu property'ye manuel olarak değer atamayacağız. SQL Server yönetecek.

        public void ChangeTitle(string title)
        {
            EnsureNotDeleted();

            var taskTitle = new TaskTitle(title);
            Title = taskTitle.Value;
        }
        // Görevi tamamlandı olarak işaretler.
        public void Complete()
        {
            EnsureNotDeleted();
            IsCompleted = true;
        }
        // Görevi tekrar açar.
        public void ReOpen()
        {
            EnsureNotDeleted();
            IsCompleted = false;
        }
        private void EnsureNotDeleted()
        {
            if (IsDeleted)
            {
                throw new DomainException("Silinmiş görev üzerinde değişiklik yapılamaz.");
            }
        }
        public void AssingTo(int userId)
        {
            EnsureNotDeleted();

            if (IsCompleted)
            {
                throw new DomainException("Tamamlanmış görev başka bir kullanıcıya atanamaz.");
            }
            if(userId <= 0)
            {
                throw new DomainException("Geçersiz kullanıcı kimliği.");
            }
            UserId = userId;
        }
    }
}
