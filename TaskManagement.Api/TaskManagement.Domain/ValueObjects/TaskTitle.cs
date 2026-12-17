using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace TaskManagement.Domain.ValueObjects
{
    public sealed record TaskTitle
    {
        public string Value { get; }

        public TaskTitle(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                throw new ArgumentException("Görev başlığı boş olamaz.");
            }
            Value = value;
        }
    }
}
