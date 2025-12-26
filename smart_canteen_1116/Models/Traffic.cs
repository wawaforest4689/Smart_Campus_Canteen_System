using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;


namespace smart_canteen_1116.Models
{
    public class Traffic
    {
        //[Key]
        public int t_WindowId { get; set; }

        public Window Window { get; set; }

        //[Required]
        public int PeopleCount { get; set; }
        //[Key]
        public DateTime time { get; set; }
    }

}