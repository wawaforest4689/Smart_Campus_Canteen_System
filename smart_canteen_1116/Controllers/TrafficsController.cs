// Controllers/TrafficsController.cs
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using smart_canteen_1116.Models;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace smart_canteen_1116.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class TrafficsController : ControllerBase
    {
        private readonly AppDbContext _context;

        public TrafficsController(AppDbContext context)
        {
            _context = context;
        }

        // GET: api/traffics
        // 获取所有人流量记录
        [HttpGet]
        public async Task<ActionResult<ApiResponse<List<Traffic>>>> GetTraffics()
        {
            try
            {
                var traffics = await _context.TrafficRecords
                    .Include(t => t.Window)
                    .OrderByDescending(t => t.time)
                    .ToListAsync();

                return Ok(new ApiResponse<List<Traffic>>
                {
                    Success = true,
                    Message = "获取人流量列表成功",
                    Data = traffics
                });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new ApiResponse<List<Traffic>>
                {
                    Success = false,
                    Message = $"服务器错误: {ex.Message}"
                });
            }
        }

        // GET: api/traffics/window/5
        // 根据窗口ID获取人流量记录
        [HttpGet("window/{windowId}")]
        public async Task<ActionResult<ApiResponse<List<Traffic>>>> GetTrafficsByWindow(int windowId)
        {
            try
            {
                var traffics = await _context.TrafficRecords
                    .Where(t => t.t_WindowId == windowId)
                    .Include(t => t.Window)
                    .OrderByDescending(t => t.time)
                    .ToListAsync();

                if (traffics == null || !traffics.Any())
                {
                    return Ok(new ApiResponse<List<Traffic>>
                    {
                        Success = true,
                        Message = "该窗口暂无人流量记录",
                        Data = new List<Traffic>()
                    });
                }

                // 计算统计数据
                var stats = new
                {
                    TotalRecords = traffics.Count,
                    AveragePeople = traffics.Average(t => t.PeopleCount),
                    MaxPeople = traffics.Max(t => t.PeopleCount),
                    MinPeople = traffics.Min(t => t.PeopleCount),
                    PeakHour = traffics
                        .GroupBy(t => t.time.Hour)
                        .OrderByDescending(g => g.Average(t => t.PeopleCount))
                        .Select(g => new { Hour = g.Key, AvgPeople = g.Average(t => t.PeopleCount) })
                        .FirstOrDefault()
                };

                return Ok(new
                {
                    success = true,
                    message = "获取窗口人流量成功",
                    data = traffics,
                    statistics = stats
                });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new ApiResponse<List<Traffic>>
                {
                    Success = false,
                    Message = $"获取人流量失败: {ex.Message}"
                });
            }
        }

        // GET: api/traffics/5/2024-01-20T12:30:00
        // 获取单个人流量记录
        [HttpGet("{windowId}/{time}")]
        public async Task<ActionResult<ApiResponse<Traffic>>> GetTraffic(int windowId, DateTime time)
        {
            try
            {
                // 注意：需要先将时间转换为仅包含日期和时间部分（去除毫秒等）
                time = new DateTime(time.Year, time.Month, time.Day, time.Hour, time.Minute, time.Second);

                var traffic = await _context.TrafficRecords
                    .Include(t => t.Window)
                    .FirstOrDefaultAsync(t => t.t_WindowId == windowId && t.time == time);

                if (traffic == null)
                {
                    return NotFound(new ApiResponse<Traffic>
                    {
                        Success = false,
                        Message = "人流量记录不存在"
                    });
                }

                return Ok(new ApiResponse<Traffic>
                {
                    Success = true,
                    Message = "获取人流量成功",
                    Data = traffic
                });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new ApiResponse<Traffic>
                {
                    Success = false,
                    Message = $"获取人流量失败: {ex.Message}"
                });
            }
        }

        // POST: api/traffics
        // 创建新人流量记录
        [HttpPost]
        public async Task<ActionResult<ApiResponse<Traffic>>> PostTraffic(Traffic traffic)
        {
            try
            {
                // 验证数据
                if (traffic.PeopleCount <= 0)
                {
                    return BadRequest(new ApiResponse<Traffic>
                    {
                        Success = false,
                        Message = "人流量必须大于0"
                    });
                }

                // 检查窗口是否存在
                var windowExists = await _context.Windows
                    .AnyAsync(w => w.Id == traffic.t_WindowId);

                if (!windowExists)
                {
                    return BadRequest(new ApiResponse<Traffic>
                    {
                        Success = false,
                        Message = "指定的窗口不存在"
                    });
                }

                // 检查是否已存在相同记录
                // 注意：需要先将时间标准化
                var normalizedTime = new DateTime(
                    traffic.time.Year, traffic.time.Month, traffic.time.Day,
                    traffic.time.Hour, traffic.time.Minute, traffic.time.Second);

                var exists = await _context.TrafficRecords
                    .AnyAsync(t => t.t_WindowId == traffic.t_WindowId && t.time == normalizedTime);

                if (exists)
                {
                    return Conflict(new ApiResponse<Traffic>
                    {
                        Success = false,
                        Message = "该时间点的人流量记录已存在"
                    });
                }

                // 设置标准化时间
                traffic.time = normalizedTime;

                // 获取窗口实体（用于导航属性）
                var window = await _context.Windows.FindAsync(traffic.t_WindowId);
                traffic.Window = window;

                _context.TrafficRecords.Add(traffic);
                await _context.SaveChangesAsync();

                return CreatedAtAction(nameof(GetTraffic),
                    new { windowId = traffic.t_WindowId, time = traffic.time },
                    new ApiResponse<Traffic>
                    {
                        Success = true,
                        Message = "人流量记录创建成功",
                        Data = traffic
                    });
            }
            catch (DbUpdateException dbEx)
            {
                return StatusCode(500, new ApiResponse<Traffic>
                {
                    Success = false,
                    Message = $"数据库更新失败: {dbEx.InnerException?.Message ?? dbEx.Message}"
                });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new ApiResponse<Traffic>
                {
                    Success = false,
                    Message = $"创建人流量记录失败: {ex.Message}"
                });
            }
        }

        // PUT: api/traffics/5/2024-01-20T12:30:00
        // 更新人流量记录
        [HttpPut("{windowId}/{time}")]
        public async Task<IActionResult> PutTraffic(int windowId, DateTime time, Traffic traffic)
        {
            try
            {
                // 标准化时间
                time = new DateTime(time.Year, time.Month, time.Day, time.Hour, time.Minute, time.Second);
                var newTime = new DateTime(
                    traffic.time.Year, traffic.time.Month, traffic.time.Day,
                    traffic.time.Hour, traffic.time.Minute, traffic.time.Second);

                // 验证ID是否匹配
                if (windowId != traffic.t_WindowId || time != newTime)
                {
                    return BadRequest(new ApiResponse<Traffic>
                    {
                        Success = false,
                        Message = "ID不匹配"
                    });
                }

                // 检查记录是否存在
                var existingTraffic = await _context.TrafficRecords
                    .FirstOrDefaultAsync(t => t.t_WindowId == windowId && t.time == time);

                if (existingTraffic == null)
                {
                    return NotFound(new ApiResponse<Traffic>
                    {
                        Success = false,
                        Message = "人流量记录不存在"
                    });
                }

                // 更新字段
                existingTraffic.PeopleCount = traffic.PeopleCount;
                // 注意：t_WindowId 和 time 是主键，不更新

                await _context.SaveChangesAsync();

                return Ok(new ApiResponse<Traffic>
                {
                    Success = true,
                    Message = "人流量记录更新成功",
                    Data = existingTraffic
                });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new ApiResponse<Traffic>
                {
                    Success = false,
                    Message = $"更新人流量记录失败: {ex.Message}"
                });
            }
        }

        // DELETE: api/traffics/5/2024-01-20T12:30:00
        // 删除人流量记录
        [HttpDelete("{windowId}/{time}")]
        public async Task<IActionResult> DeleteTraffic(int windowId, DateTime time)
        {
            try
            {
                // 标准化时间
                time = new DateTime(time.Year, time.Month, time.Day, time.Hour, time.Minute, time.Second);

                var traffic = await _context.TrafficRecords
                    .FirstOrDefaultAsync(t => t.t_WindowId == windowId && t.time == time);

                if (traffic == null)
                {
                    return NotFound(new ApiResponse<object>
                    {
                        Success = false,
                        Message = "人流量记录不存在"
                    });
                }

                _context.TrafficRecords.Remove(traffic);
                await _context.SaveChangesAsync();

                return Ok(new ApiResponse<object>
                {
                    Success = true,
                    Message = "人流量记录删除成功"
                });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new ApiResponse<object>
                {
                    Success = false,
                    Message = $"删除人流量记录失败: {ex.Message}"
                });
            }
        }

        // GET: api/traffics/statistics/hourly
        // 获取小时统计
        [HttpGet("statistics/hourly")]
        public async Task<ActionResult> GetHourlyStatistics([FromQuery] DateTime? date = null)
        {
            try
            {
                var query = _context.TrafficRecords.AsQueryable();

                if (date.HasValue)
                {
                    var startDate = date.Value.Date;
                    var endDate = startDate.AddDays(1);
                    query = query.Where(t => t.time >= startDate && t.time < endDate);
                }

                var hourlyStats = await query
                    .GroupBy(t => t.time.Hour)
                    .Select(g => new
                    {
                        Hour = g.Key,
                        AveragePeople = g.Average(t => t.PeopleCount),
                        TotalRecords = g.Count(),
                        MaxPeople = g.Max(t => t.PeopleCount),
                        MinPeople = g.Min(t => t.PeopleCount)
                    })
                    .OrderBy(h => h.Hour)
                    .ToListAsync();

                return Ok(new
                {
                    success = true,
                    message = "获取小时统计成功",
                    data = hourlyStats,
                    date = date?.ToString("yyyy-MM-dd") ?? "所有日期"
                });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new ApiResponse<object>
                {
                    Success = false,
                    Message = $"获取统计失败: {ex.Message}"
                });
            }
        }

        // GET: api/traffics/statistics/daily
        // 获取每日统计
        [HttpGet("statistics/daily")]
        public async Task<ActionResult> GetDailyStatistics(
            [FromQuery] DateTime? startDate = null,
            [FromQuery] DateTime? endDate = null)
        {
            try
            {
                var query = _context.TrafficRecords.AsQueryable();

                if (startDate.HasValue)
                    query = query.Where(t => t.time >= startDate.Value);

                if (endDate.HasValue)
                    query = query.Where(t => t.time <= endDate.Value);

                var dailyStats = await query
                    .GroupBy(t => t.time.Date)
                    .Select(g => new
                    {
                        Date = g.Key,
                        AveragePeople = g.Average(t => t.PeopleCount),
                        TotalRecords = g.Count(),
                        TotalPeople = g.Sum(t => t.PeopleCount),
                        PeakHour = g.GroupBy(t => t.time.Hour)
                                   .OrderByDescending(h => h.Average(t => t.PeopleCount))
                                   .Select(h => new { Hour = h.Key, AvgPeople = h.Average(t => t.PeopleCount) })
                                   .FirstOrDefault()
                    })
                    .OrderBy(s => s.Date)
                    .ToListAsync();

                return Ok(new
                {
                    success = true,
                    message = "获取每日统计成功",
                    data = dailyStats
                });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new ApiResponse<object>
                {
                    Success = false,
                    Message = $"获取统计失败: {ex.Message}"
                });
            }
        }

        // POST: api/traffics/batch
        // 批量创建人流量记录
        [HttpPost("batch")]
        public async Task<ActionResult<ApiResponse<object>>> PostBatchTraffic(List<Traffic> traffics)
        {
            try
            {
                if (traffics == null || !traffics.Any())
                {
                    return BadRequest(new ApiResponse<object>
                    {
                        Success = false,
                        Message = "数据不能为空"
                    });
                }

                int successCount = 0;
                int failCount = 0;
                var errors = new List<string>();

                foreach (var traffic in traffics)
                {
                    try
                    {
                        // 标准化时间
                        traffic.time = new DateTime(
                            traffic.time.Year, traffic.time.Month, traffic.time.Day,
                            traffic.time.Hour, traffic.time.Minute, traffic.time.Second);

                        // 检查是否已存在
                        var exists = await _context.TrafficRecords
                            .AnyAsync(t => t.t_WindowId == traffic.t_WindowId && t.time == traffic.time);

                        if (!exists)
                        {
                            _context.TrafficRecords.Add(traffic);
                            successCount++;
                        }
                        else
                        {
                            failCount++;
                        }
                    }
                    catch (Exception ex)
                    {
                        failCount++;
                        errors.Add($"记录 {traffics.IndexOf(traffic)}: {ex.Message}");
                    }
                }

                if (successCount > 0)
                {
                    await _context.SaveChangesAsync();
                }

                return Ok(new
                {
                    success = true,
                    message = "批量导入完成",
                    data = new
                    {
                        SuccessCount = successCount,
                        FailCount = failCount,
                        Errors = errors
                    }
                });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new ApiResponse<object>
                {
                    Success = false,
                    Message = $"批量导入失败: {ex.Message}"
                });
            }
        }
    }
}













