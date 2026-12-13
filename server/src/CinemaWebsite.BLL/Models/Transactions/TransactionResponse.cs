namespace CinemaWebsite.BLL.Models.Transactions;

public class TransactionResponse
{
    public long Id { get; set; }

    public DateTime CreatedAt { get; set; }

    // Сумма всегда положительная, как и в таблице transactions.
    public decimal Amount { get; set; }

    public string Type { get; set; } = null!;

    // Признак зачисления: пополнение и возврат — на баланс, покупка — списание.
    public bool IsIncome { get; set; }

    public string Description { get; set; } = null!;
}
