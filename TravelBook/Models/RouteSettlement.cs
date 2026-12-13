namespace TravelBook.Models
{
    public class RouteSettlement
    {
        public int Id { get; set; }

        public int RouteId { get; set; }

        public int SettlementId { get; set; }

        public int Position { get; set; }

        public TravelRoute? Route { get; set; }

        public City? Settlement { get; set; }
    }
}