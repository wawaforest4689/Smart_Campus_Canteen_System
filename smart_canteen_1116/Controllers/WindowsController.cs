// Controllers/WindowsController.cs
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
    public class WindowsController : ControllerBase
    {
        private readonly AppDbContext _context;

        public WindowsController(AppDbContext context)
        {
            _context = context;
        }

        // GET: api/windows
        // 获取所有窗口
        [HttpGet]
        public async Task<ActionResult<ApiResponse<List<Window>>>> GetWindows()
        {
            try
            {
                var windows = await _context.Windows
                    .Include(w => w.Traffics)
                    .Include(w => w.Cuisines)
                    .Include(w => w.Ingredients)
                    .OrderBy(w => w.Id)
                    .ToListAsync();

                return Ok(new ApiResponse<List<Window>>
                {
                    Success = true,
                    Message = "获取窗口列表成功",
                    Data = windows
                });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new ApiResponse<List<Window>>
                {
                    Success = false,
                    Message = $"服务器错误: {ex.Message}"
                });
            }
        }

        // GET: api/windows/5
        // 获取单个窗口及其所有关联数据
        [HttpGet("{id}")]
        public async Task<ActionResult<ApiResponse<Window>>> GetWindow(int id)
        {
            try
            {
                var window = await _context.Windows
                    .Include(w => w.Traffics)
                    .Include(w => w.Cuisines)
                    .Include(w => w.Ingredients)
                    .FirstOrDefaultAsync(w => w.Id == id);

                if (window == null)
                {
                    return NotFound(new ApiResponse<Window>
                    {
                        Success = false,
                        Message = "窗口不存在"
                    });
                }

                // 计算窗口统计数据
                var stats = new
                {
                    TrafficCount = window.Traffics?.Count ?? 0,
                    CuisineCount = window.Cuisines?.Count ?? 0,
                    IngredientCount = window.Ingredients?.Count ?? 0,
                    TotalRevenue = window.Cuisines?.Sum(c => c.sale_price * c.sale_amount) ?? 0,
                    TotalCost = window.Ingredients?.Sum(i => i.unit_price * i.pamount) ?? 0
                };

                return Ok(new
                {
                    success = true,
                    message = "获取窗口信息成功",
                    data = window,
                    statistics = stats
                });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new ApiResponse<Window>
                {
                    Success = false,
                    Message = $"获取窗口失败: {ex.Message}"
                });
            }
        }

        // POST: api/windows
        // 创建新窗口
        [HttpPost]
        public async Task<ActionResult<ApiResponse<Window>>> PostWindow(Window window)
        {
            try
            {
                // 数据验证
                if (string.IsNullOrEmpty(window.Name))
                {
                    return BadRequest(new ApiResponse<Window>
                    {
                        Success = false,
                        Message = "窗口名称不能为空"
                    });
                }

                // 检查是否已存在相同名称的窗口
                var exists = await _context.Windows
                    .AnyAsync(w => w.Name == window.Name);

                if (exists)
                {
                    return Conflict(new ApiResponse<Window>
                    {
                        Success = false,
                        Message = "窗口名称已存在"
                    });
                }

                // 设置默认值
                if (string.IsNullOrEmpty(window.Location))
                    window.Location = "未知位置";

                if (window.Traffics == null)
                    window.Traffics = new List<Traffic>();

                if (window.Cuisines == null)
                    window.Cuisines = new List<Cuisine>();

                if (window.Ingredients == null)
                    window.Ingredients = new List<Ingredient>();

                _context.Windows.Add(window);
                await _context.SaveChangesAsync();

                return CreatedAtAction(nameof(GetWindow), new { id = window.Id },
                    new ApiResponse<Window>
                    {
                        Success = true,
                        Message = "窗口创建成功",
                        Data = window
                    });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new ApiResponse<Window>
                {
                    Success = false,
                    Message = $"创建窗口失败: {ex.Message}"
                });
            }
        }

        // PUT: api/windows/5
        // 更新窗口信息
        [HttpPut("{id}")]
        public async Task<IActionResult> PutWindow(int id, Window window)
        {
            try
            {
                if (id != window.Id)
                {
                    return BadRequest(new ApiResponse<Window>
                    {
                        Success = false,
                        Message = "ID不匹配"
                    });
                }

                var existingWindow = await _context.Windows.FindAsync(id);
                if (existingWindow == null)
                {
                    return NotFound(new ApiResponse<Window>
                    {
                        Success = false,
                        Message = "窗口不存在"
                    });
                }

                // 检查名称是否与其他窗口冲突
                var nameConflict = await _context.Windows
                    .AnyAsync(w => w.Name == window.Name && w.Id != id);

                if (nameConflict)
                {
                    return Conflict(new ApiResponse<Window>
                    {
                        Success = false,
                        Message = "窗口名称已被其他窗口使用"
                    });
                }

                // 更新字段
                existingWindow.Name = window.Name;
                existingWindow.Location = window.Location;
                // 注意：Traffics, Cuisines, Ingredients 这些关联数据不在这里更新

                await _context.SaveChangesAsync();

                return Ok(new ApiResponse<Window>
                {
                    Success = true,
                    Message = "窗口更新成功",
                    Data = existingWindow
                });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new ApiResponse<Window>
                {
                    Success = false,
                    Message = $"更新窗口失败: {ex.Message}"
                });
            }
        }

        // DELETE: api/windows/5
        // 删除窗口（会检查关联数据）
        [HttpDelete("{id}")]
        public async Task<IActionResult> DeleteWindow(int id)
        {
            try
            {
                var window = await _context.Windows
                    .Include(w => w.Traffics)
                    .Include(w => w.Cuisines)
                    .Include(w => w.Ingredients)
                    .FirstOrDefaultAsync(w => w.Id == id);

                if (window == null)
                {
                    return NotFound(new ApiResponse<object>
                    {
                        Success = false,
                        Message = "窗口不存在"
                    });
                }

                // 检查是否有关联数据
                if (window.Traffics?.Count > 0 || window.Cuisines?.Count > 0 || window.Ingredients?.Count > 0)
                {
                    return BadRequest(new ApiResponse<object>
                    {
                        Success = false,
                        Message = "无法删除：该窗口存在关联的人流量、菜品或原材料记录"
                    });
                }

                _context.Windows.Remove(window);
                await _context.SaveChangesAsync();

                return Ok(new ApiResponse<object>
                {
                    Success = true,
                    Message = "窗口删除成功"
                });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new ApiResponse<object>
                {
                    Success = false,
                    Message = $"删除窗口失败: {ex.Message}"
                });
            }
        }

        // GET: api/windows/search
        // 搜索窗口
        [HttpGet("search")]
        public async Task<ActionResult<ApiResponse<List<Window>>>> SearchWindows(
            [FromQuery] string name = null,
            [FromQuery] string location = null)
        {
            try
            {
                var query = _context.Windows.AsQueryable();

                if (!string.IsNullOrEmpty(name))
                    query = query.Where(w => w.Name.Contains(name));

                if (!string.IsNullOrEmpty(location))
                    query = query.Where(w => w.Location.Contains(location));

                var windows = await query
                    .Include(w => w.Traffics)
                    .Include(w => w.Cuisines)
                    .Include(w => w.Ingredients)
                    .OrderBy(w => w.Id)
                    .ToListAsync();

                return Ok(new ApiResponse<List<Window>>
                {
                    Success = true,
                    Message = "搜索窗口成功",
                    Data = windows
                });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new ApiResponse<List<Window>>
                {
                    Success = false,
                    Message = $"搜索窗口失败: {ex.Message}"
                });
            }
        }

        // GET: api/windows/5/statistics
        // 获取窗口详细统计信息
        [HttpGet("{id}/statistics")]
        public async Task<ActionResult> GetWindowStatistics(int id)
        {
            try
            {
                var window = await _context.Windows
                    .Include(w => w.Traffics)
                    .Include(w => w.Cuisines)
                    .Include(w => w.Ingredients)
                    .FirstOrDefaultAsync(w => w.Id == id);

                if (window == null)
                {
                    return NotFound(new ApiResponse<object>
                    {
                        Success = false,
                        Message = "窗口不存在"
                    });
                }

                // 人流量统计
                var trafficStats = new
                {
                    TotalRecords = window.Traffics?.Count ?? 0,
                    AveragePeople = window.Traffics?.Count > 0
                        ? window.Traffics.Average(t => t.PeopleCount)
                        : 0,
                    PeakHour = window.Traffics?.Count > 0
                        ? window.Traffics
                            .GroupBy(t => t.time.Hour)
                            .OrderByDescending(g => g.Average(t => t.PeopleCount))
                            .Select(g => new { Hour = g.Key, AvgPeople = g.Average(t => t.PeopleCount) })
                            .FirstOrDefault()
                        : null
                };

                // 菜品销售统计
                var cuisineStats = new
                {
                    TotalRevenue = window.Cuisines?.Sum(c => c.sale_price * c.sale_amount) ?? 0,
                    TotalSales = window.Cuisines?.Sum(c => c.sale_amount) ?? 0,
                    TopCuisines = window.Cuisines?
                        .GroupBy(c => c.name)
                        .OrderByDescending(g => g.Sum(c => c.sale_amount))
                        .Take(5)
                        .Select(g => new { Name = g.Key, Sales = g.Sum(c => c.sale_amount) })
                        .ToList()
                };

                // 原材料统计
                var ingredientStats = new
                {
                    TotalCost = window.Ingredients?.Sum(i => i.unit_price * i.pamount) ?? 0,
                    TotalInventory = window.Ingredients?.Sum(i => i.lamount) ?? 0,
                    TopIngredients = window.Ingredients?
                        .GroupBy(i => i.name)
                        .OrderByDescending(g => g.Sum(i => i.pamount))
                        .Take(5)
                        .Select(g => new { Name = g.Key, Amount = g.Sum(i => i.pamount) })
                        .ToList()
                };

                return Ok(new
                {
                    success = true,
                    message = "获取窗口统计成功",
                    data = new
                    {
                        WindowInfo = new { window.Id, window.Name, window.Location },
                        TrafficStatistics = trafficStats,
                        CuisineStatistics = cuisineStats,
                        IngredientStatistics = ingredientStats
                    }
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
    }
}










