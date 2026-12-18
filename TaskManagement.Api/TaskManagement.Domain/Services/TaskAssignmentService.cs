using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using TaskManagement.Domain.Entities;
using TaskManagement.Domain.Exceptions;

namespace TaskManagement.Domain.Services
{
    public class TaskAssignmentService
    {
        private const int MaxActiveTasks = 10;

        // Görevi iş kurallarına uygun şekilde kullanıcıya atar.
        public void Assign(TaskModel task, User user, int activeTaskCount)
        {
            // Görev zaten bu kullanıcıya aitse işlem yapmaz.
            if (task.UserId == user.Id)
            {
                return;
            }

            // Kullanıcının aktif görev limitini kontrol eder.
            if (activeTaskCount >= MaxActiveTasks)
            {
                throw new DomainException("Kullanıcının aktif görev limiti dolmuştur.");
            }
            task.AssingTo(user.Id);
        }
    }
}
