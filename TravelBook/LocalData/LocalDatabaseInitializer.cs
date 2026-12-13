using Microsoft.EntityFrameworkCore;
using TravelBook.Logic;
using TravelBook.Models;

namespace TravelBook.LocalData
{
    public static class LocalDatabaseInitializer
    {
        public static void Initialize()
        {
            using var db = new LocalTravelBookDbContext();

            /*
             * Застосовуємо всі локальні міграції.
             */
            db.Database.Migrate();

            ImportCities(db);
            ImportRoutes(db);
            ImportBudget(db);
        }


        private static void ImportCities(
            LocalTravelBookDbContext db)
        {
            /*
             * Імпортуємо JSON тільки якщо SQL-таблиця порожня.
             */
            if (db.Settlements.Any())
            {
                return;
            }

            var legacyCities = DataService.LoadCities();

            if (legacyCities.Count == 0)
            {
                return;
            }

            foreach (var city in legacyCities)
            {
                city.RouteSettlements = new List<RouteSettlement>();

                city.Attractions ??= new List<Attraction>();

                foreach (var attraction in city.Attractions)
                {
                    attraction.City = city;
                }
            }

            db.Settlements.AddRange(legacyCities);

            db.SaveChanges();
        }


        private static void ImportRoutes(
            LocalTravelBookDbContext db)
        {
            if (db.Routes.Any())
            {
                return;
            }

            var legacyRoutes = DataService.LoadRoutes();

            if (legacyRoutes.Count == 0)
            {
                return;
            }

            var settlements = db.Settlements
                .AsNoTracking()
                .ToList();

            foreach (var legacyRoute in legacyRoutes)
            {
                var legacyCities =
                    legacyRoute.Cities?.ToList()
                    ?? new List<City>();

                legacyRoute.Cities =
                    new List<City>();

                legacyRoute.RouteSettlements =
                    new List<RouteSettlement>();

                db.Routes.Add(legacyRoute);

                db.SaveChanges();

                int position = 0;

                foreach (var legacyCity in legacyCities)
                {
                    var settlement =
                        settlements.FirstOrDefault(x =>
                            legacyCity.Id > 0 &&
                            x.Id == legacyCity.Id);

                    settlement ??=
                        settlements.FirstOrDefault(x =>
                            x.Name.Equals(
                                legacyCity.Name,
                                StringComparison.OrdinalIgnoreCase)
                            &&
                            x.Country.Equals(
                                legacyCity.Country,
                                StringComparison.OrdinalIgnoreCase));

                    if (settlement is null)
                    {
                        continue;
                    }

                    db.RouteSettlements.Add(
                        new RouteSettlement
                        {
                            RouteId = legacyRoute.Id,
                            SettlementId = settlement.Id,
                            Position = position++
                        });
                }

                db.SaveChanges();
            }
        }


        private static void ImportBudget(
            LocalTravelBookDbContext db)
        {
            if (db.Budgets.Any())
            {
                return;
            }

            var legacyBudget = DataService.LoadBudget();

            legacyBudget.Id = 1;

            legacyBudget.Expenses ??=
                new List<Expense>();

            foreach (var expense in legacyBudget.Expenses)
            {
                expense.Id = 0;
                expense.BudgetId = 1;
                expense.Budget = legacyBudget;
            }

            db.Budgets.Add(legacyBudget);

            db.SaveChanges();
        }
    }
}