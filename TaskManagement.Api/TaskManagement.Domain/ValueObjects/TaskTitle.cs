using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using TaskManagement.Domain.Exceptions;

namespace TaskManagement.Domain.ValueObjects
{
    public sealed record TaskTitle
    {
        public string Value { get; }

        public TaskTitle(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                throw new DomainException("Görev başlığı boş olamaz.");
            }
            Value = value;
        }
    }
}
