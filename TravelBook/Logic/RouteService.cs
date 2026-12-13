using Microsoft.EntityFrameworkCore;
using TravelBook.LocalData;
using TravelBook.Models;

namespace TravelBook.Logic
{
    public class RouteService
    {
        public IReadOnlyList<TravelRoute> GetAll()
        {
            using var db = new LocalTravelBookDbContext();

            var routes = db.Routes
                .AsNoTracking()
                .Include(route => route.RouteSettlements)
                    .ThenInclude(link => link.Settlement)
                .OrderByDescending(route => route.CreatedDate)
                .ToList();

            foreach (var route in routes)
            {
                FillCities(route);
            }

            return routes;
        }


        public TravelRoute? GetById(int id)
        {
            using var db = new LocalTravelBookDbContext();

            var route = db.Routes
                .AsNoTracking()
                .Include(x => x.RouteSettlements)
                    .ThenInclude(x => x.Settlement)
                .FirstOrDefault(x => x.Id == id);

            if (route is null)
            {
                return null;
            }

            FillCities(route);

            return route;
        }


        public void Add(TravelRoute route)
        {
            using var db = new LocalTravelBookDbContext();

            var selectedCities =
                route.Cities.ToList();

            route.Id = 0;

            if (route.CreatedDate == default)
            {
                route.CreatedDate = DateTime.Now;
            }

            route.Cities = new List<City>();

            route.RouteSettlements =
                new List<RouteSettlement>();

            db.Routes.Add(route);

            db.SaveChanges();

            SaveRouteCities(
                db,
                route.Id,
                selectedCities);

            route.Cities = selectedCities;
        }


        public void Update(TravelRoute route)
        {
            using var db = new LocalTravelBookDbContext();

            var existing = db.Routes
                .FirstOrDefault(x => x.Id == route.Id);

            if (existing is null)
            {
                return;
            }

            existing.Name = route.Name;
            existing.CreatedDate = route.CreatedDate;

            var oldLinks = db.RouteSettlements
                .Where(x => x.RouteId == route.Id)
                .ToList();

            db.RouteSettlements.RemoveRange(oldLinks);

            db.SaveChanges();

            SaveRouteCities(
                db,
                route.Id,
                route.Cities);
        }


        public void Delete(int id)
        {
            using var db = new LocalTravelBookDbContext();

            var route = db.Routes
                .FirstOrDefault(x => x.Id == id);

            if (route is null)
            {
                return;
            }

            db.Routes.Remove(route);

            db.SaveChanges();
        }


        public void MoveCityUp(
            TravelRoute route,
            int cityIndex)
        {
            if (cityIndex <= 0 ||
                cityIndex >= route.Cities.Count)
            {
                return;
            }

            (
                route.Cities[cityIndex - 1],
                route.Cities[cityIndex]
            )
            =
            (
                route.Cities[cityIndex],
                route.Cities[cityIndex - 1]
            );

            Update(route);
        }


        public void MoveCityDown(
            TravelRoute route,
            int cityIndex)
        {
            if (cityIndex < 0 ||
                cityIndex >= route.Cities.Count - 1)
            {
                return;
            }

            (
                route.Cities[cityIndex + 1],
                route.Cities[cityIndex]
            )
            =
            (
                route.Cities[cityIndex],
                route.Cities[cityIndex + 1]
            );

            Update(route);
        }


        private static void SaveRouteCities(
            LocalTravelBookDbContext db,
            int routeId,
            IEnumerable<City> cities)
        {
            int position = 0;

            foreach (var city in cities)
            {
                if (city.Id <= 0)
                {
                    continue;
                }

                db.RouteSettlements.Add(
                    new RouteSettlement
                    {
                        RouteId = routeId,
                        SettlementId = city.Id,
                        Position = position++
                    });
            }

            db.SaveChanges();
        }


        private static void FillCities(
            TravelRoute route)
        {
            route.Cities = route.RouteSettlements
                .OrderBy(x => x.Position)
                .Where(x => x.Settlement is not null)
                .Select(x => x.Settlement!)
                .ToList();
        }
    }
}