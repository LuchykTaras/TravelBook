using System.ComponentModel.DataAnnotations.Schema;
using System.Text.Json.Serialization;

namespace TravelBook.Models
{
    public class TravelRoute
    {
        public int Id { get; set; }

        public string Name { get; set; } = string.Empty;

        public DateTime CreatedDate { get; set; } = DateTime.Now;

        /*
         * Цей список потрібен існуючому UI.
         * Він формується RouteService із RouteSettlements.
         */
        [NotMapped]
        public List<City> Cities { get; set; } = new();

        /*
         * Реальний SQL-зв'язок.
         */
        [JsonIgnore]
        public List<RouteSettlement> RouteSettlements { get; set; } = new();
    }
}