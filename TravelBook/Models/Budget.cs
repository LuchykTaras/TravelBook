using System.ComponentModel.DataAnnotations.Schema;

namespace TravelBook.Models
{
    public class Budget
    {
        public int Id { get; set; } = 1;

        public decimal TotalAmount { get; set; }

        public List<Expense> Expenses { get; set; } = new();

        [NotMapped]
        public decimal Remaining =>
            TotalAmount - Expenses.Sum(expense => expense.Amount);
    }
}