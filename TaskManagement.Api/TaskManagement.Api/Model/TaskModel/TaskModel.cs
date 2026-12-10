namespace TaskManagement.Api.Model.TaskModels
{
    public class TaskModel
    {
        public int Id { get; set; }
        public string Title { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public bool IsCompleted { get; set; }
        public DateTime CreatedDate { get; set; }
        public bool IsDeleted { get; set; }
        public DateTime? DeletedDate { get; set; }
        public int Priority { get; set; }
        public int UserId { get; set; }
        public virtual User User { get; set; } = null!; // İlişkili kullanıcıyı temsil eder.
        public virtual ICollection<Comment> Comments { get; set; } = new List<Comment>();  // Göreve ait yorumları temsil eder.
        public virtual ICollection<Tag> Tags { get; set; } = new List<Tag>();  // Göreve ait etiketleri temsil eder.

        public byte[] RowVersion { get; set; } = null!; // Kaydın versiyon bilgisini tutar.
        //Bu property'ye manuel olarak değer atamayacağız. SQL Server yönetecek.
    }
}
