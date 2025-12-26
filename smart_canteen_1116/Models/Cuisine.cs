using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;


namespace smart_canteen_1116.Models
{
    public class Cuisine
    {
        //[Key]
        public int dishId { get; set; }
        //[Key]
        public int c_WindowId { get; set; }

        public Window Window { get; set; }
        //[Required]
        public string name { get; set; }
        //[Required]
        public float sale_price { get; set; }
        //[Required]
        public int sale_amount { get; set; }
        //[Key]
        public DateTime date { get; set; }
        //[Required]
        public string category { get; set; }
        //[Required]
        public string components { get; set; }


    }



}
