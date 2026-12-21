using System.Security.Claims;

namespace TaskManagement.Application.Interfaces
{
    public interface IJwtService
    {
        string GenerateToken(IEnumerable<Claim> claims);
    }
}
