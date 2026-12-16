namespace TaskManagement.Domain.Entities
{
    public class UserProfile
    {
        public int Id { get; set; }
        public string? Bio { get; set; }
        public string? ProfilePictureUrl { get; set; }
        public int UserId { get; set; }
        public virtual User User { get; set; } = null!;
    }
}
