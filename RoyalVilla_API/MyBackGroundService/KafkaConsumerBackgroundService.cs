using RoyalVilla_API.Services.IServices;

namespace RoyalVilla_API.MyBackGroundService
{
    public class KafkaConsumerBackgroundService : BackgroundService
    {
        private readonly IServiceScopeFactory _serviceScopeFactory;
        public KafkaConsumerBackgroundService(IServiceScopeFactory serviceScopeFactory)
        {
            _serviceScopeFactory = serviceScopeFactory;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            using (var scope = _serviceScopeFactory.CreateScope())
            {
                var kafkaConsumerService = scope.ServiceProvider.GetRequiredService<IKafkaConsumer>();
                await kafkaConsumerService.ConsumerAsync();
            }
        }
    }
}