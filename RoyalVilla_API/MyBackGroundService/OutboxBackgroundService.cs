using Newtonsoft.Json;
using RoyalVilla.DTO;
using RoyalVilla_API.Data;
using RoyalVilla_API.Services.IServices;
using Microsoft.EntityFrameworkCore;

namespace RoyalVilla_API.MyBackGroundService
{
    public class OutboxBackgroundService : BackgroundService
    {
        private readonly IServiceScopeFactory _serviceScope;
        private readonly ILogger<OutboxBackgroundService> _logger;
        public OutboxBackgroundService(IServiceScopeFactory serviceScope, ILogger<OutboxBackgroundService> logger)
        {
            _serviceScope = serviceScope;
            _logger = logger;
        }
        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            var workerId = $"{Environment.MachineName}-{Guid.NewGuid()}";

            while (!stoppingToken.IsCancellationRequested)
            {
                using (var scope = _serviceScope.CreateScope())
                {
                    var dbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
                    var KafkaProducer = scope.ServiceProvider.GetRequiredService<IKafkaProducer>();
                    //var pendingMessages = await dbContext.OutboxMessages.Where(x => x.status == "Pending").ToListAsync(stoppingToken);              
                    var pendingMessages = await dbContext.OutboxMessages
                        .FromSqlInterpolated($@"EXEC dbo.ClaimPendingOutboxMessages
                                                @BatchSize = {10},
                                                @WorkerId = {workerId},
                                                @LeaseMinutes = {2}")
                        .ToListAsync();


                    foreach (var message in pendingMessages)
                    {
                        try
                        {
                            var payload = JsonConvert.DeserializeObject<PaymentMessageDTO>(message.payload);
                            var CheckKafkaMessage = await KafkaProducer.ProducerAsync("booking-events", payload);

                            if (CheckKafkaMessage)
                            {
                                message.status = "Published";
                                message.ProcessedTime = DateTime.UtcNow;
                                message.LockedBy = null;
                                message.LockedUntil = null;
                            }
                            else
                            {
                                message.RetryCount++;

                                if (message.RetryCount >= 5)
                                {
                                    message.status = "DeadLetter";
                                    message.LockedBy = null;
                                    message.LockedUntil = null;
                                }
                                else
                                {
                                    message.status = "Pending";
                                    message.LockedBy = null;
                                    message.LockedUntil = null;
                                }

                            }
                        }
                        catch (OperationCanceledException)
                                    when (stoppingToken.IsCancellationRequested)
                        {
                            throw;
                        }
                        catch (Exception ex)
                        {
                            message.RetryCount++;

                            if (message.RetryCount >= 5)
                            {
                                message.status = "DeadLetter";
                            }
                            else
                            {
                                message.status = "Pending";
                            }
                            // Log the exception
                            _logger.LogError(ex, "Unexpected error in OutboxBackgroundService");
                        }

                    }
                    await dbContext.SaveChangesAsync(stoppingToken);
                }
                await Task.Delay(TimeSpan.FromSeconds(10), stoppingToken);
            }
        }
    }
}
