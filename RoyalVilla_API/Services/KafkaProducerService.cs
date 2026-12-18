using Newtonsoft.Json;
using RoyalVilla.DTO;
using RoyalVilla_API.Services.IServices;
using Confluent.Kafka;

namespace RoyalVilla_API.Services
{
    public class KafkaProducerService : IKafkaProducer
    {
        private readonly IProducer<string, string> _producer;
        public KafkaProducerService()
        {
            _producer = new ProducerBuilder<string, string>(new ProducerConfig
            {
                BootstrapServers = "localhost:9092"
            }).Build();
        }

        public async Task<bool> ProducerAsync(string BookingEvents, PaymentMessageDTO message)
        {
            var currentMessage = JsonConvert.SerializeObject(message);

            var bookingMessage = new Message<string, string>
            {
                Key = message.bookVillaId,
                Value = currentMessage
            };

            var result = await _producer.ProduceAsync(
                BookingEvents,
                bookingMessage
            );

            if (result.Status == PersistenceStatus.Persisted)
            {
                return true;
            }
            else
            {
                return false;
            }
        }
    }
}
