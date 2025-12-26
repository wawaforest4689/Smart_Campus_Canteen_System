using System;
using System.ComponentModel.DataAnnotations;

namespace smart_canteen_1116.Models
{
    public class Ingredient
    {
        //[Key]
        public int I_WindowId { get; set; }
        //[Key]
        public int Id { get; set; }
        //[Key]
        public DateTime purchase_in { get; set; }

        //[Required]
        public string name { get; set; }
        //[Required]
        public float pamount { get; set; }
        //[Required]
        public float unit_price { get; set; }

        public float lamount { get; set; }

        public Window Window { get; set; }
    }
}

