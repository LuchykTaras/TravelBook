using System.Text.Json.Serialization;

namespace TravelBook.Models
{
    public class Expense
    {
        public int Id { get; set; }

        public int BudgetId { get; set; } = 1;

        public string Title { get; set; } = string.Empty;

        public ExpenseCategory Category { get; set; }

        public decimal Amount { get; set; }

        public DateTime Date { get; set; } = DateTime.Now;

        [JsonIgnore]
        public Budget? Budget { get; set; }

        public string CategoryDisplayName => Category switch
        {
            ExpenseCategory.Housing => "Житло",
            ExpenseCategory.Transport => "Транспорт",
            ExpenseCategory.Food => "Їжа",
            ExpenseCategory.Attractions => "Визначні місця",
            ExpenseCategory.Other => "Інше",
            _ => "Інше"
        };
    }
}