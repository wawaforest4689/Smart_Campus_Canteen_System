using Microsoft.EntityFrameworkCore;

namespace smart_canteen_1116.Models
{
    public class AppDbContext : DbContext
    {
        public AppDbContext(DbContextOptions<AppDbContext> options)
            : base(options)
        {
        }

        public DbSet<Window> Windows { get; set; }
        public DbSet<Traffic> TrafficRecords { get; set; }
        public DbSet<Cuisine> Cuisines { get; set; }
        public DbSet<Ingredient> Ingredients { get; set; }

        protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
        {
            // 指定SQLite数据库文件路径
            optionsBuilder.UseSqlite("Data Source=canteen_traffic.db");
        }

        protected override void OnModelCreating(ModelBuilder b)
        {
            // 1. 先声明主表是复合主键
            b.Entity<Cuisine>()
             .HasKey(o => new { o.c_WindowId, o.dishId, o.date });

            // 2. 再声明子表的外键
            b.Entity<Cuisine>()
             .HasOne(c => c.Window)       
             .WithMany(o => o.Cuisines)
             .HasForeignKey(oi => oi.c_WindowId)
             .OnDelete(DeleteBehavior.Cascade);   

            b.Entity<Cuisine>()
                .Property(c => c.name)
                .IsRequired()
                .HasMaxLength(20);

            b.Entity<Cuisine>()
        .Property(c => c.sale_price)
        .IsRequired();

            b.Entity<Cuisine>()
        .Property(c => c.sale_amount)
        .IsRequired();

            b.Entity<Cuisine>()
        .Property(c => c.category)
        .IsRequired()
        .HasMaxLength(10);

            b.Entity<Cuisine>()
        .Property(c => c.components)
        .IsRequired();

            // 1. 先声明主表是复合主键
            b.Entity<Ingredient>()
             .HasKey(o => new { o.I_WindowId, o.Id, o.purchase_in });

            // 2. 再声明子表的外键
            b.Entity<Ingredient>()
             .HasOne(c => c.Window)        // Cuisine 有一个 Order
             .WithMany(o => o.Ingredients)   // Order 有多个 Cuisine
             .HasForeignKey(oi => oi.I_WindowId)  // 顺序、个数、类型必须对得上
             .OnDelete(DeleteBehavior.Cascade);   // 可选

            b.Entity<Ingredient>()
                .Property(c => c.name)
                .IsRequired()
                .HasMaxLength(30);

            b.Entity<Ingredient>()
        .Property(c => c.unit_price)
        .IsRequired();

            b.Entity<Ingredient>()
        .Property(c => c.pamount)
        .IsRequired();

            // 1. 先声明主表是复合主键
            b.Entity<Traffic>()
             .HasKey(o => new { o.t_WindowId, o.time });

            // 2. 再声明子表的外键
            b.Entity<Traffic>()
             .HasOne(c => c.Window)    
             .WithMany(o => o.Traffics)  
             .HasForeignKey(oi => oi.t_WindowId)
             .OnDelete(DeleteBehavior.Cascade);   

            b.Entity<Traffic>()
                .Property(c => c.PeopleCount)
                .IsRequired();

        }
    }
}

