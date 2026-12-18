using RoyalVilla_API.Models;
using System;
using System.Collections.Generic;
using System.Text;

namespace RoyalVilla.DTO
{
    public class PaymentMessageDTO
    {
        public int BookingId { get; set; }
        public decimal Amount { get; set; }
        public string bookVillaId { get; set; }
        public string Name { get; set; }
        public Guid EventId { get; set; }
        public DateTime CheckIn { get; set; }
        public DateTime CheckOut { get; set; }
        public decimal NumberOfNights { get; set; }
        public List<BookingGuestDTO> Guests { get; set; } = new();
    }
}
