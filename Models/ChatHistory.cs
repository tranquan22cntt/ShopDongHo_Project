using System;
using System.ComponentModel.DataAnnotations;

namespace ShopDongHo_Project.Models
{
    public class ChatHistory
    {
        public int Id { get; set; }

        public int? UserId { get; set; }

        [Required]
        public string UserMessage { get; set; } = string.Empty;

        [Required]
        public string AiReply { get; set; } = string.Empty;

        public DateTime CreatedAt { get; set; } = DateTime.Now;

        public User? User { get; set; }
    }
}