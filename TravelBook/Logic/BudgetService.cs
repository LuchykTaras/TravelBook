using Microsoft.EntityFrameworkCore;
using TravelBook.LocalData;
using TravelBook.Models;

namespace TravelBook.Logic
{
    public class BudgetService
    {
        public BudgetService()
        {
            EnsureBudget();
        }


        public Budget GetBudget()
        {
            using var db = new LocalTravelBookDbContext();

            var budget = db.Budgets
                .AsNoTracking()
                .Include(x => x.Expenses)
                .FirstOrDefault(x => x.Id == 1);

            return budget ?? new Budget
            {
                Id = 1,
                TotalAmount = 0,
                Expenses = new List<Expense>()
            };
        }


        public void SetTotalAmount(decimal totalAmount)
        {
            using var db = new LocalTravelBookDbContext();

            var budget = GetTrackedBudget(db);

            budget.TotalAmount =
                Math.Max(0, totalAmount);

            db.SaveChanges();
        }


        public void AddExpense(Expense expense)
        {
            using var db = new LocalTravelBookDbContext();

            GetTrackedBudget(db);

            expense.Id = 0;
            expense.BudgetId = 1;

            expense.Amount =
                Math.Max(0, expense.Amount);

            expense.Date =
                expense.Date == default
                    ? DateTime.Now
                    : expense.Date;

            expense.Budget = null;

            db.Expenses.Add(expense);

            db.SaveChanges();
        }


        public void RemoveExpense(Expense expense)
        {
            using var db = new LocalTravelBookDbContext();

            Expense? existing = null;

            if (expense.Id > 0)
            {
                existing = db.Expenses
                    .FirstOrDefault(x =>
                        x.Id == expense.Id);
            }

            existing ??= db.Expenses
                .FirstOrDefault(x =>
                    x.BudgetId == 1
                    &&
                    x.Title == expense.Title
                    &&
                    x.Category == expense.Category
                    &&
                    x.Amount == expense.Amount
                    &&
                    x.Date == expense.Date);

            if (existing is null)
            {
                return;
            }

            db.Expenses.Remove(existing);

            db.SaveChanges();
        }


        public IReadOnlyDictionary<
            ExpenseCategory,
            decimal> GetExpensesByCategory()
        {
            using var db = new LocalTravelBookDbContext();

            return db.Expenses
                .AsNoTracking()
                .Where(x => x.BudgetId == 1)
                .ToList()
                .GroupBy(x => x.Category)
                .ToDictionary(
                    group => group.Key,
                    group => group.Sum(x => x.Amount));
        }


        public void Reload()
        {
            /*
             * SQLite читається при кожному запиті,
             * тому ручне Reload більше не потрібне.
             */
        }


        private static void EnsureBudget()
        {
            using var db = new LocalTravelBookDbContext();

            if (db.Budgets.Any(x => x.Id == 1))
            {
                return;
            }

            db.Budgets.Add(
                new Budget
                {
                    Id = 1,
                    TotalAmount = 0
                });

            db.SaveChanges();
        }


        private static Budget GetTrackedBudget(
            LocalTravelBookDbContext db)
        {
            var budget = db.Budgets
                .FirstOrDefault(x => x.Id == 1);

            if (budget is not null)
            {
                return budget;
            }

            budget = new Budget
            {
                Id = 1,
                TotalAmount = 0
            };

            db.Budgets.Add(budget);

            db.SaveChanges();

            return budget;
        }
    }
}