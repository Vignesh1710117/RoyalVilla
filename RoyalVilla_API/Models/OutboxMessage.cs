namespace RoyalVilla_API.Models
{
    public class OutboxMessage
    {
        public Guid Id { get; set; }
        public int bookingId { get; set; }
        public string payload { get; set; }
        public string EventType { get; set; }
        public DateTime CreatedAt { get; set; }
        public int RetryCount { get; set; }
        public string? status { get; set; }
        public DateTime? ProcessedTime { get; set; }
        public DateTime? LockedUntil { get; set; }
        public string? LockedBy { get; set; }
    }
}
