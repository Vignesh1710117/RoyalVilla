namespace RoyalVilla_API.Services.IServices
{
    public interface IKafkaConsumer
    {
        Task<bool> ConsumerAsync();
    }
}
