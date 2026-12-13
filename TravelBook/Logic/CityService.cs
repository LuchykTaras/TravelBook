using Microsoft.EntityFrameworkCore;
using TravelBook.LocalData;
using TravelBook.Models;

namespace TravelBook.Logic
{
    public class CityService
    {
        public IReadOnlyList<City> GetAll()
        {
            using var db = new LocalTravelBookDbContext();

            return db.Settlements
                .AsNoTracking()
                .Include(city => city.Attractions)
                .OrderBy(city => city.Country)
                .ThenBy(city => city.Name)
                .ToList();
        }


        public IEnumerable<City> Search(string? query)
        {
            if (string.IsNullOrWhiteSpace(query))
            {
                return GetAll();
            }

            var normalizedQuery =
                query.Trim().ToLowerInvariant();

            using var db = new LocalTravelBookDbContext();

            return db.Settlements
                .AsNoTracking()
                .Include(city => city.Attractions)
                .Where(city =>
                    city.Name.ToLower().Contains(normalizedQuery)
                    ||
                    city.Country.ToLower().Contains(normalizedQuery))
                .OrderBy(city => city.Country)
                .ThenBy(city => city.Name)
                .ToList();
        }


        public City? GetById(int id)
        {
            using var db = new LocalTravelBookDbContext();

            return db.Settlements
                .AsNoTracking()
                .Include(city => city.Attractions)
                .FirstOrDefault(city => city.Id == id);
        }


        public void Add(City city)
        {
            using var db = new LocalTravelBookDbContext();

            city.Id = 0;

            city.Attractions ??=
                new List<Attraction>();

            foreach (var attraction in city.Attractions)
            {
                attraction.Id = 0;
                attraction.City = city;
            }

            db.Settlements.Add(city);

            db.SaveChanges();
        }


        public void Update(City city)
        {
            using var db = new LocalTravelBookDbContext();

            var existing = db.Settlements
                .FirstOrDefault(x => x.Id == city.Id);

            if (existing is null)
            {
                return;
            }

            existing.Name = city.Name;
            existing.Country = city.Country;
            existing.Description = city.Description;
            existing.ImagePath = city.ImagePath;

            db.SaveChanges();
        }


        public void Delete(int id)
        {
            using var db = new LocalTravelBookDbContext();

            var city = db.Settlements
                .FirstOrDefault(x => x.Id == id);

            if (city is null)
            {
                return;
            }

            db.Settlements.Remove(city);

            db.SaveChanges();
        }


        public IEnumerable<Attraction> GetAttractions(
            int cityId,
            AttractionCategory? filter = null)
        {
            using var db = new LocalTravelBookDbContext();

            var query = db.Landmarks
                .AsNoTracking()
                .Where(x => x.CityId == cityId);

            if (filter.HasValue)
            {
                query = query.Where(
                    x => x.Category == filter.Value);
            }

            return query.ToList();
        }


        public void AddAttraction(
            int cityId,
            Attraction attraction)
        {
            using var db = new LocalTravelBookDbContext();

            bool cityExists =
                db.Settlements.Any(x => x.Id == cityId);

            if (!cityExists)
            {
                throw new InvalidOperationException(
                    "Місто або село не знайдено.");
            }

            attraction.Id = 0;
            attraction.CityId = cityId;
            attraction.City = null;

            attraction.Rating =
                Math.Clamp(attraction.Rating, 1, 5);

            db.Landmarks.Add(attraction);

            db.SaveChanges();
        }


        public void UpdateAttraction(
            int cityId,
            Attraction attraction)
        {
            using var db = new LocalTravelBookDbContext();

            var existing = db.Landmarks
                .FirstOrDefault(x =>
                    x.Id == attraction.Id
                    &&
                    x.CityId == cityId);

            if (existing is null)
            {
                return;
            }

            existing.Name = attraction.Name;
            existing.Category = attraction.Category;
            existing.Address = attraction.Address;
            existing.EntryPrice = attraction.EntryPrice;
            existing.Rating =
                Math.Clamp(attraction.Rating, 1, 5);

            db.SaveChanges();
        }


        public void DeleteAttraction(
            int cityId,
            int attractionId)
        {
            using var db = new LocalTravelBookDbContext();

            var attraction = db.Landmarks
                .FirstOrDefault(x =>
                    x.Id == attractionId
                    &&
                    x.CityId == cityId);

            if (attraction is null)
            {
                return;
            }

            db.Landmarks.Remove(attraction);

            db.SaveChanges();
        }
    }
}