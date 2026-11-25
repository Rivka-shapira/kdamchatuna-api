using System;
using System.Collections.Generic;

namespace KdamChatuna.Core.Entities
{
    public class Vendor
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string? Phone { get; set; }
        public string? Address { get; set; }
        public int CategoryId { get; set; }
        public int OwnerMemberId { get; set; }

        public Category Category { get; set; } = null!;
        public Member Owner { get; set; } = null!;
        public ICollection<ServiceSlot> Slots { get; set; } = new List<ServiceSlot>();
        public ICollection<Tag> Tags { get; set; } = new List<Tag>();
    }
}