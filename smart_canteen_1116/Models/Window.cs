using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace smart_canteen_1116.Models
{
    public class Window
    {
        [Key]
        public int Id { get; set; }
        [Required]
        public string Name { get; set; }
        public string Location { get; set; }

        public List<Traffic> Traffics { get; set; }
        public List<Ingredient> Ingredients { get; set; }
        public List<Cuisine> Cuisines { get; set; }
    }
}


