using Confluent.Kafka;
using Newtonsoft.Json;
using RoyalVilla.DTO;
using RoyalVilla_API.Data;
using RoyalVilla_API.Models;
using RoyalVilla_API.Services.IServices;

namespace RoyalVilla_API.Services
{
    public class KafkaConsumerService : IKafkaConsumer
    {
        private readonly ApplicationDbContext _db;
        public KafkaConsumerService(ApplicationDbContext db)
        {   
            _db = db;
        }
        public async Task<bool>  ConsumerAsync()
        {
            var config = new ConsumerConfig
            {
                BootstrapServers = "localhost:9092",
                GroupId = "booking-email-group",
                AutoOffsetReset = AutoOffsetReset.Earliest,
                EnableAutoCommit = false,
                EnableAutoOffsetStore = false
            };

            using var consumer = new ConsumerBuilder<string, string>(config).Build();
            consumer.Subscribe("booking-events");
            try
            {
                while (true)
                {
                    var result = consumer.Consume();
                    try
                    {
                        var Message = JsonConvert.DeserializeObject<PaymentMessageDTO>(result.Message.Value);

                        var EventId = Message.EventId;

                        var containsEvent = _db.ProcessedEvents.Any(e => e.EventId == EventId);

                        if(containsEvent)
                        {
                            Console.WriteLine($"Duplicate event detected: {EventId}. Skipping processing.");
                        }
                        else
                        {
                            var processedEvent = new ProcessedEvent
                            {
                                EventId = EventId,
                                ProcessedAt = DateTime.UtcNow
                            };
                            await _db.ProcessedEvents.AddAsync(processedEvent);
                            await _db.SaveChangesAsync();
                        }

                        consumer.StoreOffset(result);
                        consumer.Commit();

                        Console.WriteLine("Offset committed successfully");
                    }
                    catch (Exception ex)
                    {
                        Console.WriteLine($"Processing failed: {ex.Message}");
                    }


                }
            }
            catch (OperationCanceledException)
            {
                Console.WriteLine("Consumer stopped.");
            }

            return await Task.FromResult(true);
        }
    }
}
