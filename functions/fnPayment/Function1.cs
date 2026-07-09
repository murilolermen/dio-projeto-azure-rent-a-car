using System;
using System.Text.Json;
using System.Threading.Tasks;
using Azure.Messaging.ServiceBus;
using fnPayment.Model;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace fnPayment;

public class Payment
{
    private readonly ILogger<Payment> _logger;
    private readonly IConfiguration _configuration;
    private readonly string[] StatusList = { "Aprovado", "Reprovado", "Em análise" };
    private readonly Random _random = new Random();

    public Payment(ILogger<Payment> logger, IConfiguration configuration)
    {
        _logger = logger;
        _configuration = configuration;
    }

    [Function(nameof(Payment))]
    [CosmosDBOutput("%CosmosDb%", "%CosmosContainer%", Connection = "CosmosDBConnection", CreateIfNotExists = true)]
    public async Task<object?> Run(
        // ATENÇÃO: Adicionei "ServiceBusConnection" aqui, pois estava vazio ("") no seu código
        [ServiceBusTrigger("payment-queue", Connection = "ServiceBusConnection")]
        ServiceBusReceivedMessage message,
        ServiceBusMessageActions messageActions)
    {
        _logger.LogInformation("Message ID: {id}", message.MessageId);
        _logger.LogInformation("Message Body: {body}", message.Body);
        _logger.LogInformation("Message Content-Type: {contentType}", message.ContentType);

        PaymentModel payment = null;

        try
        {
            payment = JsonSerializer.Deserialize<PaymentModel>(message.Body.ToString(), new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true
            });

            if (payment == null)
            {
                await messageActions.DeadLetterMessageAsync(message, null, "Failed to deserialize the message body to PaymentModel.");
                return null; // Correção: Adicionado o return para parar a execução se for nulo
            }

            int index = _random.Next(StatusList.Length);
            string status = StatusList[index];
            payment.Status = status;

            if (status == "Aprovado")
            {
                payment.DataAprovacao = DateTime.UtcNow;
                await SentToNotificationQueue(payment);
            }

            return payment;
        }
        catch (Exception ex)
        {
            await messageActions.DeadLetterMessageAsync(message, null, $"Erro: {ex.Message}");
            return null;
        }
        finally
        {
            await messageActions.CompleteMessageAsync(message);
        }

        // A linha duplicada de CompleteMessageAsync que causava o Erro CS0162 foi removida daqui.
    }

    private async Task SentToNotificationQueue(PaymentModel payment)
    {
        // Correção: GetConnectionString já retorna uma string, não precisa de .Value
        var connectionString = _configuration.GetConnectionString("ServiceBusConnection");
        var queueName = _configuration.GetSection("NotificationQueue").Value.ToString();

        var serviceBusClient = new ServiceBusClient(connectionString);
        var sender = serviceBusClient.CreateSender(queueName);

        // Correção: A sintaxe de inicialização do objeto foi ajustada
        var message = new ServiceBusMessage(JsonSerializer.Serialize(payment))
        {
            ContentType = "application/json"
        };

        message.ApplicationProperties["IdPayment"] = payment.idPayment;
        message.ApplicationProperties["type"] = "notification";
        message.ApplicationProperties["message"] = "Pagamento Aprovado com sucesso";

        try
        {
            await sender.SendMessageAsync(message);
            _logger.LogInformation("Payment message sent to notification queue: {messageId}", message.MessageId);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error sending payment message to notification queue: {messageId}", message.MessageId);
        }
        finally
        {
            await sender.DisposeAsync();
            await serviceBusClient.DisposeAsync();
        }
    }
}