using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.EntityFrameworkCore;
using smart_canteen_1116.Models;
using smart_canteen_1116.Services;


namespace smart_canteen_1116
{
    public class Startup
    {
        public void ConfigureServices(IServiceCollection services)
        {
            // 添加MVC服务（支持控制器和视图）
            services.AddControllersWithViews();

            // 如果你也需要Web API
            services.AddControllers();

            // ✅ 【新增这行】将 AppDbContext 注册为服务
            // 这会告诉 DI 容器：当有代码请求 AppDbContext 时，请使用 SQLite 并连接到指定的数据库文件。
            services.AddDbContext<AppDbContext>(options =>
                options.UseSqlite("Data Source=canteen_traffic.db"));

            // 添加PythonPredictionService
            services.AddScoped<PythonPredictionService>();
            services.AddHttpContextAccessor();
        }

        public void Configure(IApplicationBuilder app, IWebHostEnvironment env)
        {
            if (env.IsDevelopment())
            {
                app.UseDeveloperExceptionPage();
            }
            else
            {
                app.UseExceptionHandler("/Home/Error");
                app.UseHsts();
            }

            app.UseHttpsRedirection();
            app.UseStaticFiles(); // 启用静态文件（CSS、JS等）
            app.UseRouting();

            app.UseEndpoints(endpoints =>
            {
                // MVC路由
                endpoints.MapControllerRoute(
                    name: "default",
                    pattern: "{controller=Home}/{action=Index}/{id?}");

                // Web API路由（如果需要）
                endpoints.MapControllers();
            });
        }
    }
}