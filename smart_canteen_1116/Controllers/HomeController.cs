using Microsoft.AspNetCore.Mvc;
using smart_canteen_1116.Models;
using Microsoft.EntityFrameworkCore;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Hosting;
using OfficeOpenXml;
using System.IO;
using System.Linq;
using System;
using System.Collections.Generic;
using System.Globalization;
using smart_canteen_1116.Services;


namespace smart_canteen_1116.Controllers
{
    public class HomeController : Controller
    {
        private readonly AppDbContext _context;
        // 在HomeController中添加依赖注入
        private readonly PythonPredictionService _predictionService;
        private readonly IWebHostEnvironment _environment;

        public HomeController(
            AppDbContext context,
            PythonPredictionService predictionService,
            IWebHostEnvironment environment)
        {
            _context = context;
            _predictionService = predictionService;
            _environment = environment;
        }

        // GET: /Home/Index
        public async Task<IActionResult> Index()
        {
            ViewData["Title"] = "智能食堂管理系统";
            ViewData["WindowCount"] = await _context.Windows.CountAsync();
            ViewData["TrafficRecordCount"] = await _context.TrafficRecords.CountAsync();
            ViewData["CuisineCount"] = await _context.Cuisines?.CountAsync();
            ViewData["IngredientCount"] = await _context.Ingredients?.CountAsync();

            return View();
        }

        // POST: 上传窗口数据Excel
        [HttpPost]
        public async Task<IActionResult> UploadWindowExcel(IFormFile excelFile)
        {
            if (excelFile == null || excelFile.Length == 0)
            {
                TempData["WindowErrorMessage"] = "请选择有效的Excel文件";
                return RedirectToAction("Index");
            }

            try
            {
                var result = await ProcessWindowExcel(excelFile);
                if (result.Success)
                {
                    TempData["WindowSuccessMessage"] = $"成功导入 {result.Count} 条窗口记录";
                }
                else
                {
                    TempData["WindowErrorMessage"] = result.Message;
                }
            }
            catch (Exception ex)
            {
                TempData["WindowErrorMessage"] = $"窗口数据导入失败: {ex.Message}";
            }

            return RedirectToAction("Index");
        }

        // POST: 上传菜品数据Excel
        [HttpPost]
        public async Task<IActionResult> UploadCuisineExcel(IFormFile excelFile)
        {
            if (excelFile == null || excelFile.Length == 0)
            {
                TempData["CuisineErrorMessage"] = "请选择有效的Excel文件";
                return RedirectToAction("Index");
            }

            try
            {
                var result = await ProcessCuisineExcel(excelFile);
                if (result.Success)
                {
                    TempData["CuisineSuccessMessage"] = $"成功导入 {result.Count} 条菜品记录";
                }
                else
                {
                    TempData["CuisineErrorMessage"] = result.Message;
                }
            }
            catch (Exception ex)
            {
                TempData["CuisineErrorMessage"] = $"菜品数据导入失败: {ex.Message}";
            }

            return RedirectToAction("Index");
        }

        // POST: 上传原材料数据Excel
        [HttpPost]
        public async Task<IActionResult> UploadIngredientExcel(IFormFile excelFile)
        {
            if (excelFile == null || excelFile.Length == 0)
            {
                TempData["IngredientErrorMessage"] = "请选择有效的Excel文件";
                return RedirectToAction("Index");
            }

            try
            {
                var result = await ProcessIngredientExcel(excelFile);
                if (result.Success)
                {
                    TempData["IngredientSuccessMessage"] = $"成功导入 {result.Count} 条原材料记录";
                }
                else
                {
                    TempData["IngredientErrorMessage"] = result.Message;
                }
            }
            catch (Exception ex)
            {
                TempData["IngredientErrorMessage"] = $"原材料数据导入失败: {ex.Message}";
            }

            return RedirectToAction("Index");
        }

        // POST: 上传人流量数据Excel
        [HttpPost]
        public async Task<IActionResult> UploadTrafficExcel(IFormFile excelFile)
        {
            if (excelFile == null || excelFile.Length == 0)
            {
                TempData["TrafficErrorMessage"] = "请选择有效的Excel文件";
                return RedirectToAction("Index");
            }

            try
            {
                var result = await ProcessTrafficExcel(excelFile);
                if (result.Success)
                {
                    TempData["TrafficSuccessMessage"] = $"成功导入 {result.Count} 条人流量记录";
                }
                else
                {
                    TempData["TrafficErrorMessage"] = result.Message;
                }
            }
            catch (Exception ex)
            {
                TempData["TrafficErrorMessage"] = $"人流量数据导入失败: {ex.Message}";
            }

            return RedirectToAction("Index");
        }

        // POST: 执行综合预测分析
        [HttpPost]
        public async Task<IActionResult> RunComprehensivePrediction()
        {
            try
            {
                // 获取所有相关数据
                var trafficData = await _context.TrafficRecords.ToListAsync();
                var cuisineData = await _context.Cuisines.ToListAsync();
                var ingredientData = await _context.Ingredients.ToListAsync();

                if (trafficData.Count == 0 && cuisineData.Count == 0)
                {
                    TempData["PredictionErrorMessage"] = "数据不足，请先上传人流量和菜品数据";
                    return RedirectToAction("Index");
                }

                // 生成综合预测报告
                var report = new List<string>();
                report.Add("📊 智能食堂综合分析报告");
                report.Add("生成时间: " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
                report.Add("==================================");

                // 人流量分析
                if (trafficData.Count > 0)
                {
                    var avgTraffic = trafficData.Average(t => t.PeopleCount);
                    var peakHour = trafficData
                        .GroupBy(t => t.time.Hour)
                        .OrderByDescending(g => g.Average(t => t.PeopleCount))
                        .First();

                    report.Add("\n👥 人流量分析:");
                    report.Add($"• 平均人流量: {avgTraffic:F0} 人/小时");
                    report.Add($"• 高峰时段: {peakHour.Key}:00 ({peakHour.Average(t => t.PeopleCount):F0} 人)");
                    report.Add($"• 总记录数: {trafficData.Count} 条");
                }

                // 菜品销售分析
                if (cuisineData.Count > 0)
                {
                    var totalSales = cuisineData.Sum(c => c.sale_amount * c.sale_price);
                    var topCuisine = cuisineData
                        .GroupBy(c => c.name)
                        .OrderByDescending(g => g.Sum(c => c.sale_amount))
                        .First();

                    report.Add("\n🍽️ 菜品销售分析:");
                    report.Add($"• 总销售额: ¥{totalSales:F2}");
                    report.Add($"• 最受欢迎菜品: {topCuisine.Key} ({topCuisine.Sum(c => c.sale_amount)} 份)");
                    report.Add($"• 菜品种类数: {cuisineData.Select(c => c.name).Distinct().Count()} 种");
                }

                // 原材料分析
                if (ingredientData.Count > 0)
                {
                    var totalCost = ingredientData.Sum(i => i.pamount * i.unit_price);
                    var mostUsed = ingredientData
                        .GroupBy(i => i.name)
                        .OrderByDescending(g => g.Sum(i => i.pamount))
                        .First();

                    report.Add("\n🥦 原材料分析:");
                    report.Add($"• 原材料总成本: ¥{totalCost:F2}");
                    report.Add($"• 使用最多原料: {mostUsed.Key} ({mostUsed.Sum(i => i.pamount):F1} 单位)");
                    report.Add($"• 原料种类数: {ingredientData.Select(i => i.name).Distinct().Count()} 种");
                }

                // 综合建议
                report.Add("\n💡 运营建议:");

                if (trafficData.Count > 0)
                {
                    var avgTraffic = trafficData.Average(t => t.PeopleCount);
                    if (avgTraffic > 100)
                        report.Add("• 人流量较大，建议增加服务窗口和人员");
                    else if (avgTraffic < 30)
                        report.Add("• 人流量较小，可考虑推出促销活动");
                }

                if (cuisineData.Count > 0 && ingredientData.Count > 0)
                {
                    report.Add("• 根据销售数据优化菜品组合");
                    report.Add("• 监控原材料库存，避免缺货或浪费");
                }

                TempData["PredictionResult"] = string.Join("\n",report);
                TempData["PredictionSuccessMessage"] = "综合分析完成！";
            }
            catch (Exception ex)
            {
                TempData["PredictionErrorMessage"] = $"分析失败: {ex.Message}";
            }

            return RedirectToAction("Index");
        }

        // 日期字符串解析 工具函数
        public DateTime ParseWithSingleFormat(string dateStr,string format= "yyyy-MM-dd HH:mm")
        {
            DateTime result;

            // 尝试解析
            bool success = DateTime.TryParseExact(
                dateStr,                    // 要解析的字符串
                format,                     // 格式字符串
                CultureInfo.InvariantCulture, // 文化信息（使用不变文化避免本地化问题）
                DateTimeStyles.None,        // 样式选项
                out result                  // 输出结果
            );

            if (success)
            {
                Console.WriteLine($"解析成功: {result:yyyy-MM-dd}");
                return result;
            }
            else
            {
                //Console.WriteLine("解析失败");
                throw new Exception("解析失败");
            }
        }

        // 以下是各个处理方法的私有实现
        private async Task<(bool Success, int Count, string Message)> ProcessWindowExcel(IFormFile file)
        {
            int count = 0;

            using (var stream = new MemoryStream())
            {
                await file.CopyToAsync(stream);
                ExcelPackage.LicenseContext = LicenseContext.NonCommercial;

                using (var package = new ExcelPackage(stream))
                {
                    var worksheet = package.Workbook.Worksheets[0];
                    var rowCount = worksheet.Dimension?.Rows ?? 0;

                    for (int row = 2; row <= rowCount; row++)
                    {
                        try
                        {
                            var id = worksheet.Cells[row, 1].Text.Trim();
                            var name = worksheet.Cells[row, 2].Text.Trim();
                            var location = worksheet.Cells[row, 3].Text.Trim();

                            if (!int.TryParse(id, out int windowId))
                                continue;

                            var window = new Window
                            {
                                Id=windowId,
                                Name = name,
                                Location = location,
                            };

                            _context.Windows.Add(window);
                            count++;
                        }
                        catch
                        {
                            continue;
                        }
                    }

                    if (count > 0)
                        await _context.SaveChangesAsync();
                }
            }

            return (true, count, "");
        }

        private async Task<(bool Success, int Count, string Message)> ProcessCuisineExcel(IFormFile file)
        {
            int count = 0;
            int duplicateCount = 0;
            int errorCount = 0;
            var errorMessages = new List<string>();

            try
            {
                using (var stream = new MemoryStream())
                {
                    await file.CopyToAsync(stream);
                    ExcelPackage.LicenseContext = LicenseContext.NonCommercial;

                    using (var package = new ExcelPackage(stream))
                    {
                        var worksheet = package.Workbook.Worksheets[0];
                        var rowCount = worksheet.Dimension?.Rows ?? 0;

                        Console.WriteLine($"开始解析菜品数据，共 {rowCount - 1} 行数据");

                        // 用于跟踪已处理的复合主键，避免重复
                        var processedKeys = new HashSet<(int windowId, int dishId, DateTime date)>();

                        for (int row = 2; row <= rowCount; row++)
                        {
                            try
                            {
                                var windowIdStr = worksheet.Cells[row, 1].Text.Trim();
                                var dishIdStr = worksheet.Cells[row, 2].Text.Trim();
                                var readdate = worksheet.Cells[row, 3].Text.Trim();
                                var amountStr = worksheet.Cells[row, 4].Text.Trim();
                                var name = worksheet.Cells[row, 5].Text.Trim();
                                var priceStr = worksheet.Cells[row, 6].Text.Trim();
                                var category = worksheet.Cells[row, 7].Text.Trim();

                                // 验证必填字段
                                if (string.IsNullOrWhiteSpace(windowIdStr) ||
                                    string.IsNullOrWhiteSpace(dishIdStr) ||
                                    string.IsNullOrWhiteSpace(name) ||
                                    string.IsNullOrWhiteSpace(priceStr) ||
                                    string.IsNullOrWhiteSpace(amountStr))
                                {
                                    errorCount++;
                                    errorMessages.Add($"第{row}行: 必填字段为空");
                                    continue;
                                }

                                // 解析数值
                                if (!int.TryParse(windowIdStr, out int windowId))
                                {
                                    errorCount++;
                                    errorMessages.Add($"第{row}行: 窗口ID '{windowIdStr}' 格式错误");
                                    continue;
                                }

                                if (!int.TryParse(dishIdStr, out int dishId))
                                {
                                    errorCount++;
                                    errorMessages.Add($"第{row}行: 菜品ID '{dishIdStr}' 格式错误");
                                    continue;
                                }

                                if (!float.TryParse(priceStr, out float price))
                                {
                                    errorCount++;
                                    errorMessages.Add($"第{row}行: 单价 '{priceStr}' 格式错误");
                                    continue;
                                }

                                if (!int.TryParse(amountStr, out int amount))
                                {
                                    errorCount++;
                                    errorMessages.Add($"第{row}行: 销量 '{amountStr}' 格式错误");
                                    continue;
                                }

                                // 解析日期
                                DateTime date = ParseWithSingleFormat(readdate,"yyyy-MM-dd");

                                // 检查窗口是否存在
                                var windowExists = await _context.Windows.AnyAsync(w => w.Id == windowId);
                                if (!windowExists)
                                {
                                    errorCount++;
                                    errorMessages.Add($"第{row}行: 窗口ID {windowId} 不存在");
                                    continue;
                                }

                                // 检查复合主键是否唯一（在本次导入中）
                                var key = (windowId, dishId, date);
                                if (processedKeys.Contains(key))
                                {
                                    duplicateCount++;
                                    errorMessages.Add($"第{row}行: 重复的复合主键 (窗口{windowId}, 菜品{dishId}, 日期{date:yyyy-MM-dd})");
                                    continue;
                                }

                                // 检查数据库中是否已存在相同复合主键的记录
                                var existingRecord = await _context.Cuisines
                                    .FirstOrDefaultAsync(c =>
                                        c.c_WindowId == windowId &&
                                        c.dishId == dishId &&
                                        c.date.Date == date.Date);

                                if (existingRecord != null)
                                {
                                    // 更新现有记录
                                    existingRecord.name = name;
                                    existingRecord.sale_price = price;
                                    existingRecord.sale_amount = amount;
                                    existingRecord.category = category;
                                    existingRecord.components = string.IsNullOrWhiteSpace(existingRecord.components) ? "" : existingRecord.components;

                                    _context.Cuisines.Update(existingRecord);
                                    Console.WriteLine($"更新已有记录: 窗口{windowId}, 菜品{dishId}, 日期{date:yyyy-MM-dd}");
                                }
                                else
                                {
                                    // 创建新记录
                                    var cuisine = new Cuisine
                                    {
                                        c_WindowId = windowId,
                                        dishId = dishId, // 这是复合主键的一部分，不是自增ID
                                        name = name,
                                        sale_price = price,
                                        sale_amount = amount,
                                        category = category,
                                        components = "", // 根据Excel格式，第7列是分类，没有components列
                                        date = date
                                    };

                                    _context.Cuisines.Add(cuisine);
                                    Console.WriteLine($"添加新记录: 窗口{windowId}, 菜品{dishId}, 日期{date:yyyy-MM-dd}");
                                }

                                processedKeys.Add(key);
                                count++;
                            }
                            catch (Exception ex)
                            {
                                errorCount++;
                                errorMessages.Add($"第{row}行处理失败: {ex.Message}");
                                Console.WriteLine($"第{row}行异常: {ex.Message}");
                            }
                        }

                        // 保存更改
                        if (count > 0)
                        {
                            try
                            {
                                await _context.SaveChangesAsync();
                                Console.WriteLine($"成功保存 {count} 条菜品记录");
                            }
                            catch (DbUpdateException dbEx)
                            {
                                // 处理数据库更新异常（可能是复合主键冲突）
                                return (false, 0, $"保存到数据库时出错: {dbEx.InnerException?.Message ?? dbEx.Message}");
                            }
                        }

                        // 返回结果
                        string message = $"成功导入 {count} 条记录";
                        if (duplicateCount > 0)
                        {
                            message += $"，跳过 {duplicateCount} 条重复记录";
                        }
                        if (errorCount > 0)
                        {
                            message += $"，失败 {errorCount} 条";
                            if (errorMessages.Count > 0)
                            {
                                message += $"，错误: {string.Join("; ", errorMessages.Take(3))}";
                                if (errorMessages.Count > 3) message += "...";
                            }
                        }

                        return (true, count, message);
                    }
                }
            }
            catch (Exception ex)
            {
                return (false, 0, $"解析文件时发生错误: {ex.Message}");
            }
        }

        private async Task<(bool Success, int Count, string Message)> ProcessIngredientExcel(IFormFile file)
        {
            int count = 0;

            using (var stream = new MemoryStream())
            {
                await file.CopyToAsync(stream);
                ExcelPackage.LicenseContext = LicenseContext.NonCommercial;

                using (var package = new ExcelPackage(stream))
                {
                    var worksheet = package.Workbook.Worksheets[0];
                    var rowCount = worksheet.Dimension?.Rows ?? 0;

                    for (int row = 2; row <= rowCount; row++)
                    {
                        try
                        {
                            var windowIdStr = worksheet.Cells[row, 1].Text.Trim();
                            var idStr = worksheet.Cells[row, 2].Text.Trim();
                            var name = worksheet.Cells[row, 3].Text.Trim();
                            var dateStr = worksheet.Cells[row, 4].Text.Trim();
                            var pamountStr = worksheet.Cells[row, 5].Text.Trim();
                            var lamountStr = worksheet.Cells[row, 6].Text.Trim();
                            var priceStr = worksheet.Cells[row, 7].Text.Trim();

                            if (!int.TryParse(windowIdStr, out int windowId) ||
                                !int.TryParse(idStr, out int id)||
                                !float.TryParse(priceStr, out float price) ||
                                !float.TryParse(pamountStr, out float pamount))
                                continue;
                            if (!float.TryParse(lamountStr,out float lamount))
                            {
                                Console.WriteLine("left amount is empty or of invalid type.Still recording.");
                                lamount = float.NaN;
                            }

                            DateTime date = ParseWithSingleFormat(dateStr, "yyyy-MM-dd");

                            var ingredient = new Ingredient
                            {
                                I_WindowId = windowId,
                                Id=id,
                                name = name,
                                purchase_in = date,
                                pamount = pamount,
                                lamount=lamount,
                                unit_price = price,
                            };

                            _context.Ingredients.Add(ingredient);
                            count++;
                        }
                        catch
                        {
                            continue;
                        }
                    }

                    if (count > 0)
                        await _context.SaveChangesAsync();
                }
            }

            return (true, count, "");
        }


        private async Task<(bool Success, int Count, string Message)> ProcessTrafficExcel(IFormFile file)
        {
            int count = 0;

            using (var stream = new MemoryStream())
            {
                await file.CopyToAsync(stream);
                ExcelPackage.LicenseContext = LicenseContext.NonCommercial;

                using (var package = new ExcelPackage(stream))
                {
                    var worksheet = package.Workbook.Worksheets[0];
                    var rowCount = worksheet.Dimension?.Rows ?? 0;

                    for (int row = 2; row <= rowCount; row++)
                    {
                        try
                        {
                            var windowIdStr = worksheet.Cells[row, 1].Text.Trim();
                            var peopleCountStr = worksheet.Cells[row, 2].Text.Trim();
                            var timeStr = worksheet.Cells[row, 3].Text.Trim();

                            if (!int.TryParse(windowIdStr, out int windowId) ||
                                !int.TryParse(peopleCountStr, out int peopleCount))
                                continue;

                            DateTime time = ParseWithSingleFormat(timeStr,"yyyy-MM-dd HH:mm");

                            // 检查窗口是否存在
                            var window = await _context.Windows.FindAsync(windowId);
                            if (window == null)
                                continue;

                            // 检查是否已存在相同记录
                            var exists = await _context.TrafficRecords
                                .AnyAsync(t => t.t_WindowId == windowId && t.time == time);

                            if (exists)
                                continue;

                            var traffic = new Traffic
                            {
                                t_WindowId = windowId,
                                PeopleCount = peopleCount,
                                time = time,
                                Window = window
                            };

                            _context.TrafficRecords.Add(traffic);
                            count++;
                        }
                        catch
                        {
                            continue;
                        }
                    }

                    if (count > 0)
                        await _context.SaveChangesAsync();
                }
            }

            return (true, count, "");
        }

        // -----Python脚本调用（宋知恒+AI编写）-----

        // 添加新的预测方法
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> RunPythonPrediction()
        {
            try
            {
                var result = await _predictionService.RunPredictionAsync();

                if (result.Success)
                {
                    // 保存Python预测结果
                    TempData["PythonPredictionResult"] = result.PredictionResult;
                    TempData["PythonSuccessMessage"] = "Python机器学习预测完成！";

                    // 生成图片URL（用于前端显示）
                    var imageBaseUrl = $"{Request.Scheme}://{Request.Host}/images/predictions/";
                    ViewBag.PredictionImages = new
                    {
                        ModelComparison = $"{imageBaseUrl}模型性能对比.png?t={DateTime.Now.Ticks}",
                        FuturePrediction = $"{imageBaseUrl}未来7天销量预测.png?t={DateTime.Now.Ticks}",
                        DishTrends = $"{imageBaseUrl}各菜品预测趋势.png?t={DateTime.Now.Ticks}"
                    };
                }
                else
                {
                    TempData["PythonErrorMessage"] = result.Message;
                }
            }
            catch (Exception ex)
            {
                TempData["PythonErrorMessage"] = $"Python预测执行失败: {ex.Message}";
            }

            return RedirectToAction("Index");
        }

        // -----下载报告等辅助功能-----
        // 下载预测报告
        // 下载预测报告
        [HttpGet]
        public IActionResult DownloadPythonReport()
        {
            var reportPath = _predictionService.GetReportFilePath();

            if (!System.IO.File.Exists(reportPath))
            {
                TempData["ErrorMessage"] = "预测报告文件不存在";
                return RedirectToAction("Index");
            }

            var fileName = $"预测报告_{DateTime.Now:yyyyMMddHHmmss}.xlsx";
            var fileBytes = System.IO.File.ReadAllBytes(reportPath);

            return File(fileBytes, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", fileName);
        }

        // 清空预测结果
        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult ClearPythonResults()
        {
            try
            {
                // 清理生成的图片
                var imagesDir = Path.Combine(_environment.WebRootPath, "images", "predictions");
                if (Directory.Exists(imagesDir))
                {
                    foreach (var file in Directory.GetFiles(imagesDir))
                    {
                        System.IO.File.Delete(file);
                    }
                }

                // 清理临时文件
                var tempDir = Path.Combine(_environment.WebRootPath, "temp");
                if (Directory.Exists(tempDir))
                {
                    Directory.Delete(tempDir, true);
                }

                TempData["SuccessMessage"] = "Python预测结果已清空";
            }
            catch (Exception ex)
            {
                TempData["ErrorMessage"] = $"清空失败: {ex.Message}";
            }

            return RedirectToAction("Index");
        }

        // py预测结果查询
        // 在 HomeController 中添加测试方法
        [HttpGet]
        public IActionResult TestPaths()
        {
            try
            {
                var result = new
                {
                    // 使用依赖注入的环境
                    ContentRootPath = _environment?.ContentRootPath ?? "null",
                    WebRootPath = _environment?.WebRootPath ?? "null",
                    EnvironmentName = _environment?.EnvironmentName ?? "null",

                    // 使用其他方式获取路径
                    CurrentDirectory = Directory.GetCurrentDirectory(),
                    BaseDirectory = AppDomain.CurrentDomain.BaseDirectory,
                    ApplicationPath = Path.GetDirectoryName(typeof(Program).Assembly.Location),

                    // 检查 Scripts 目录是否存在
                    ScriptsPath1 = Path.Combine(_environment?.ContentRootPath ?? "", "Scripts"),
                    ScriptsPath1Exists = Directory.Exists(Path.Combine(_environment?.ContentRootPath ?? "", "Scripts")),

                    ScriptsPath2 = Path.Combine(Directory.GetCurrentDirectory(), "Scripts"),
                    ScriptsPath2Exists = Directory.Exists(Path.Combine(Directory.GetCurrentDirectory(), "Scripts")),

                    ScriptsPath3 = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Scripts"),
                    ScriptsPath3Exists = Directory.Exists(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Scripts")),

                    // 检查文件是否存在
                    ReportFile1 = Path.Combine(_environment?.ContentRootPath ?? "", "Scripts", "未来7天销量预测.xlsx"),
                    ReportFile1Exists = System.IO.File.Exists(Path.Combine(_environment?.ContentRootPath ?? "", "Scripts", "未来7天销量预测.xlsx")),

                    ReportFile2 = Path.Combine(Directory.GetCurrentDirectory(), "Scripts", "未来7天销量预测.xlsx"),
                    ReportFile2Exists = System.IO.File.Exists(Path.Combine(Directory.GetCurrentDirectory(), "Scripts", "未来7天销量预测.xlsx")),

                    ReportFile3 = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Scripts", "未来7天销量预测.xlsx"),
                    ReportFile3Exists = System.IO.File.Exists(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Scripts", "未来7天销量预测.xlsx"))
                };

                return Json(result);
            }
            catch (Exception ex)
            {
                return Json(new { Error = ex.Message, StackTrace = ex.StackTrace });
            }
        }
    }

    // 辅助类，用于返回处理结果
    public class UploadResult
    {
        public bool Success { get; set; }
        public int Count { get; set; }
        public string Message { get; set; }
    }


}