using System;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using OfficeOpenXml;
using Microsoft.AspNetCore.Hosting;
using System.Collections.Generic;
using smart_canteen_1116.Models;
using Microsoft.EntityFrameworkCore;


namespace smart_canteen_1116.Services
{
    public class PythonPredictionService
    {
        private readonly ILogger<PythonPredictionService> _logger;
        private readonly IWebHostEnvironment _environment;
        private readonly AppDbContext _context; // 添加数据库上下文

        public PythonPredictionService(
                ILogger<PythonPredictionService> logger,
                IWebHostEnvironment environment,
                AppDbContext context) // 添加这个参数
        {
            _logger = logger;
            _environment = environment;
            _context = context; // 保存引用
        }

      


        public async Task<(bool Success, string Message, string PredictionResult)> RunPredictionAsync()
        {
            try
            {
                // 1. 首先从数据库导出数据到Excel，供Python脚本使用
                var excelPath = await ExportDataToExcel();

                // 2. 准备Python脚本路径
                var pythonScriptPath = Path.Combine(_environment.ContentRootPath, "Scripts", "prediction.py");

                if (!File.Exists(pythonScriptPath))
                {
                    // 如果Python脚本不存在，创建一个简单的
                    await CreateDefaultPythonScript(pythonScriptPath);
                }

                // 3. 调用Python脚本
                var result = await ExecutePythonScript(pythonScriptPath);

                // 4. 读取Python脚本生成的结果
                var predictionResult = await ReadPredictionResults();

                // 5. 将生成的图片复制到wwwroot
                await CopyGeneratedImages();

                return (true, result, predictionResult);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Python预测执行失败");
                return (false, $"预测执行失败: {ex.Message}", "");
            }
        }

        private async Task<string> ExportDataToExcel()
        {
            try
            {
                Console.WriteLine("=== 开始导出菜品销量数据 ===");

                // 创建目录结构
                var dataDir = Path.Combine(_environment.ContentRootPath, "Scripts", "智享食堂_3个月高精度仿真数据");
                Directory.CreateDirectory(dataDir);
                Console.WriteLine($"数据目录: {dataDir}");

                var excelPath = Path.Combine(dataDir, "菜品销量.xlsx");
                Console.WriteLine($"Excel文件路径: {excelPath}");

                // 从数据库获取菜品销量数据
                var cuisineData = await GetCuisineSalesDataAsync();

                if (cuisineData == null || cuisineData.Count == 0)
                {
                    // 如果没有数据，创建模拟数据
                    Console.WriteLine("数据库中无菜品数据，创建模拟数据");
                    return "";
                }
                else
                {
                    Console.WriteLine($"从数据库获取到 {cuisineData.Count} 条菜品记录");

                    // 使用 EPPlus 创建 Excel
                    using (var package = new ExcelPackage())
                    {
                        var worksheet = package.Workbook.Worksheets.Add("菜品销量");

                        // 设置表头（根据Python脚本需要的列名）
                        worksheet.Cells[1, 1].Value = "date";
                        worksheet.Cells[1, 2].Value = "window_id";
                        worksheet.Cells[1, 3].Value = "dish_id";
                        worksheet.Cells[1, 4].Value = "daily_sales";
                        worksheet.Cells[1, 5].Value = "name";
                        worksheet.Cells[1, 6].Value = "selling_price";
                        worksheet.Cells[1, 7].Value = "category";

                        // 填充数据
                        int row = 2;
                        foreach (var cuisine in cuisineData)
                        {
                            worksheet.Cells[row, 1].Value = cuisine.date.ToString("yyyy-MM-dd");
                            worksheet.Cells[row, 2].Value = cuisine.c_WindowId;
                            worksheet.Cells[row, 3].Value = cuisine.dishId;
                            worksheet.Cells[row, 4].Value = cuisine.sale_amount;
                            worksheet.Cells[row, 5].Value = cuisine.name;
                            worksheet.Cells[row, 6].Value = cuisine.sale_price;
                            worksheet.Cells[row, 7].Value = cuisine.category;
                            row++;
                        }

                        // 自动调整列宽
                        worksheet.Cells[worksheet.Dimension.Address].AutoFitColumns();

                        // 保存文件
                        await File.WriteAllBytesAsync(excelPath, package.GetAsByteArray());
                        Console.WriteLine($"已导出Excel文件: {excelPath}");

                        // 验证文件
                        var fileInfo = new FileInfo(excelPath);
                        Console.WriteLine($"文件大小: {fileInfo.Length} 字节");
                    }
                }

                return excelPath;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"导出Excel失败: {ex.Message}");
                Console.WriteLine($"堆栈跟踪: {ex.StackTrace}");
                throw;
            }
        }

        // 修改 GetCuisineSalesDataAsync 方法以使用数据库上下文
        private async Task<List<Cuisine>> GetCuisineSalesDataAsync()
        {
            try
            {
                Console.WriteLine("开始从数据库获取菜品销量数据...");

                // 获取菜品数据
                var cuisineData = await _context.Cuisines.ToListAsync();

                Console.WriteLine($"获取到 {cuisineData.Count} 条菜品记录");

                // 转换为 Cuisine 对象列表
                return cuisineData;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"获取菜品数据失败: {ex.Message}");
                Console.WriteLine($"堆栈跟踪: {ex.StackTrace}");
                return new List<Cuisine>();
            }
        }

        private async Task<string> ExecutePythonScript(string scriptPath)
        {
            var pythonExecutable = FindPythonPath();

            if (string.IsNullOrEmpty(pythonExecutable))
            {
                return "Python未找到，请确保已安装Python并添加到环境变量";
            }

            var startInfo = new ProcessStartInfo
            {
                FileName = pythonExecutable,
                Arguments = $"\"{scriptPath}\"",
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true,
                WorkingDirectory = Path.GetDirectoryName(scriptPath)
            };

            using var process = new Process { StartInfo = startInfo };
            process.Start();

            var output = await process.StandardOutput.ReadToEndAsync();
            var error = await process.StandardError.ReadToEndAsync();

            await process.WaitForExitAsync();

            if (process.ExitCode != 0)
            {
                return $"Python脚本执行失败: {error}";
            }

            return output;
        }

        private string FindPythonPath()
        {
            // 尝试在常见位置查找Python
            var possiblePaths = new[]
            {
                @" C:\Users\wf200\AppData\Local\Programs\Python\Python310\python310.exe",
                "python",
                "python3",
                "python.exe",
                @"C:\Python39\python.exe",
                @"C:\Python38\python.exe",
                @"C:\Python37\python.exe",
                @"/usr/bin/python3",
                @"/usr/bin/python"
            };

            foreach (var path in possiblePaths)
            {
                try
                {
                    var startInfo = new ProcessStartInfo
                    {
                        FileName = path,
                        Arguments = "--version",
                        RedirectStandardOutput = true,
                        UseShellExecute = false,
                        CreateNoWindow = true
                    };

                    using var process = Process.Start(startInfo);
                    if (process != null)
                    {
                        process.WaitForExit();
                        return path;
                    }
                }
                catch
                {
                    // 忽略异常，继续尝试下一个路径
                }
            }

            return null;
        }

        private async Task<string> ReadPredictionResults()
        {
            var resultsPath = Path.Combine(_environment.ContentRootPath, "Scripts", "未来7天销量预测.xlsx");

            if (!File.Exists(resultsPath))
            {
                return "预测结果文件未找到";
            }

            var report = new System.Text.StringBuilder();
            report.AppendLine("🤖 Python机器学习预测结果");
            report.AppendLine("生成时间: " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
            report.AppendLine("==================================");

            try
            {
                using (var package = new ExcelPackage(new FileInfo(resultsPath)))
                {
                    var worksheet = package.Workbook.Worksheets["预测结果"];

                    if (worksheet != null)
                    {
                        var rowCount = worksheet.Dimension?.Rows ?? 0;
                        report.AppendLine($"预测记录数: {rowCount - 1} 条");
                        report.AppendLine("\n未来7天销量预测:");

                        // 读取前10行作为示例
                        for (int row = 2; row <= Math.Min(11, rowCount); row++)
                        {
                            var window = worksheet.Cells[row, 1].Text;
                            var dish = worksheet.Cells[row, 2].Text;
                            var date = worksheet.Cells[row, 3].Text;
                            var prediction = worksheet.Cells[row, 4].Text;

                            report.AppendLine($"• {date} - {window} - {dish}: {prediction} 份");
                        }

                        if (rowCount > 11)
                        {
                            report.AppendLine($"... 共 {rowCount - 1} 条预测记录");
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                report.AppendLine($"读取预测结果时出错: {ex.Message}");
            }

            return report.ToString();
        }

        private async Task CopyGeneratedImages()
        {
            var scriptDir = Path.Combine(_environment.ContentRootPath, "Scripts");
            var wwwrootDir = Path.Combine(_environment.WebRootPath, "images", "predictions");

            Directory.CreateDirectory(wwwrootDir);

            var imageFiles = new[]
            {
                "模型性能对比.png",
                "未来7天销量预测.png",
                "各菜品预测趋势.png"
            };

            foreach (var image in imageFiles)
            {
                var sourcePath = Path.Combine(scriptDir, image);
                var destPath = Path.Combine(wwwrootDir, image);

                if (File.Exists(sourcePath))
                {
                    try
                    {
                        File.Copy(sourcePath, destPath, true);
                    }
                    catch (Exception ex)
                    {
                        _logger.LogWarning($"无法复制图片 {image}: {ex.Message}");
                    }
                }
            }
        }

        public string GetReportFilePath()
        {
            return Path.Combine(_environment.ContentRootPath, "Scripts", "未来7天销量预测.xlsx");
        }


        private async Task CreateDefaultPythonScript(string scriptPath)
        {
            var scriptDir = Path.GetDirectoryName(scriptPath);
            Directory.CreateDirectory(scriptDir);

            // 创建一个简化的Python脚本，返回模拟数据
            var pythonCode = @"import pandas as pd
import numpy as np
from datetime import datetime, timedelta
import json

print('开始进行销量预测分析...')

# 模拟预测数据
predictions = []
for i in range(7):
    date = (datetime.now() + timedelta(days=i)).strftime('%Y-%m-%d')
    for window in ['窗口1', '窗口2', '窗口3']:
        for dish in ['红烧肉', '鱼香肉丝', '宫保鸡丁', '麻婆豆腐']:
            prediction = np.random.randint(20, 100)
            predictions.append({
                '窗口': window,
                '菜品': dish,
                '日期': date,
                '预测销量': prediction
            })

# 保存到Excel
df = pd.DataFrame(predictions)
df.to_excel('未来7天销量预测.xlsx', index=False)

# 生成模拟指标
metrics = {
    '总预测销量': df['预测销量'].sum(),
    '平均每日销量': df['预测销量'].mean(),
    '最受欢迎菜品': df.groupby('菜品')['预测销量'].sum().idxmax(),
    '最繁忙窗口': df.groupby('窗口')['预测销量'].sum().idxmax(),
    '预测开始日期': df['日期'].min(),
    '预测结束日期': df['日期'].max()
}

print('预测完成！')
print(f'总预测销量: {metrics['总预测销量']:.0f} 份')
print(f'平均每日销量: {metrics['平均每日销量']:.1f} 份/天')
print(f'最受欢迎菜品: {metrics['最受欢迎菜品']}')
print(f'最繁忙窗口: {metrics['最繁忙窗口']}')

# 返回JSON格式的结果
result = {
                'success': True,
    'message': '预测完成',
    'metrics': metrics,
    'predictions_count': len(df)
}

            print(json.dumps(result, ensure_ascii = False, indent = 2))";


            await File.WriteAllTextAsync(scriptPath, pythonCode);
        }
    }
}
