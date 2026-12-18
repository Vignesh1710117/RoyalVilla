using RoyalVilla.DTO;

namespace RoyalVilla_API.Services.IServices
{
    public interface IKafkaProducer
    {
        Task<bool> ProducerAsync(string topic, PaymentMessageDTO message);
    }
}
    