// Controllers/CuisinesController.cs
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
    public class CuisinesController : ControllerBase
    {
        private readonly AppDbContext _context;

        public CuisinesController(AppDbContext context)
        {
            _context = context;
        }

        // GET: api/cuisines
        // 获取所有菜品记录
        [HttpGet]
        public async Task<ActionResult<IEnumerable<Cuisine>>> GetCuisines()
        {
            try
            {
                var cuisines = await _context.Cuisines
                    .Include(c => c.Window) // 包含关联的窗口信息
                    .ToListAsync();

                return Ok(new ApiResponse<List<Cuisine>>
                {
                    Success = true,
                    Message = "获取菜品列表成功",
                    Data = cuisines
                });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new ApiResponse<object>
                {
                    Success = false,
                    Message = $"服务器错误: {ex.Message}"
                });
            }
        }

        // GET: api/cuisines/window/5
        // 根据窗口ID获取菜品记录
        [HttpGet("window/{windowId}")]
        public async Task<ActionResult<IEnumerable<Cuisine>>> GetCuisinesByWindow(int windowId)
        {
            try
            {
                var cuisines = await _context.Cuisines
                    .Where(c => c.c_WindowId == windowId)
                    .Include(c => c.Window)
                    .OrderByDescending(c => c.date)
                    .ToListAsync();

                if (cuisines == null || !cuisines.Any())
                {
                    return Ok(new ApiResponse<List<Cuisine>>
                    {
                        Success = true,
                        Message = "该窗口暂无菜品记录",
                        Data = new List<Cuisine>()
                    });
                }

                // 计算统计数据
                var stats = new
                {
                    totalCount = cuisines.Count,
                    totalRevenue = cuisines.Sum(c => c.sale_price * c.sale_amount),
                    mostPopular = cuisines
                        .GroupBy(c => c.name)
                        .OrderByDescending(g => g.Sum(c => c.sale_amount))
                        .Select(g => new { Name = g.Key, Sales = g.Sum(c => c.sale_amount) })
                        .FirstOrDefault()
                };

                return Ok(new
                {
                    success = true,
                    message = "获取窗口菜品成功",
                    data = cuisines,
                    statistics = stats
                });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new ApiResponse<object>
                {
                    Success = false,
                    Message = $"获取菜品失败: {ex.Message}"
                });
            }
        }

        // GET: api/cuisines/5
        // 获取单个菜品记录（根据复合主键）
        [HttpGet("{windowId}/{id}/{date}")]
        public async Task<ActionResult<Cuisine>> GetCuisine(int windowId, int id, DateTime date)
        {
            try
            {
                var cuisine = await _context.Cuisines
                    .Include(c => c.Window)
                    .FirstOrDefaultAsync(c => c.c_WindowId == windowId &&
                                             c.dishId == id &&
                                             c.date == date);

                if (cuisine == null)
                {
                    return NotFound(new ApiResponse<object>
                    {
                        Success = false,
                        Message = "菜品记录不存在"
                    });
                }

                return Ok(new ApiResponse<Cuisine>
                {
                    Success = true,
                    Message = "获取菜品成功",
                    Data = cuisine
                });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new ApiResponse<object>
                {
                    Success = false,
                    Message = $"获取菜品失败: {ex.Message}"
                });
            }
        }

        // POST: api/cuisines
        // 创建新菜品记录
        [HttpPost]
        public async Task<ActionResult<Cuisine>> PostCuisine(Cuisine cuisine)
        {
            try
            {
                // 验证数据
                if (string.IsNullOrEmpty(cuisine.name))
                {
                    return BadRequest(new ApiResponse<object>
                    {
                        Success = false,
                        Message = "菜品名称不能为空"
                    });
                }

                if (cuisine.sale_price <= 0 || cuisine.sale_amount <= 0)
                {
                    return BadRequest(new ApiResponse<object>
                    {
                        Success = false,
                        Message = "价格和销量必须大于0"
                    });
                }

                // 检查窗口是否存在
                var windowExists = await _context.Windows
                    .AnyAsync(w => w.Id == cuisine.c_WindowId);

                if (!windowExists)
                {
                    return BadRequest(new ApiResponse<object>
                    {
                        Success = false,
                        Message = "指定的窗口不存在"
                    });
                }

                // 检查是否已存在相同记录
                var exists = await _context.Cuisines
                    .AnyAsync(c => c.c_WindowId == cuisine.c_WindowId &&
                                  c.dishId == cuisine.dishId &&
                                  c.date == cuisine.date);

                if (exists)
                {
                    return Conflict(new ApiResponse<object>
                    {
                        Success = false,
                        Message = "该菜品记录已存在"
                    });
                }

                // 自动设置部分属性
                cuisine.date = cuisine.date.Date; // 确保只保留日期部分

                _context.Cuisines.Add(cuisine);
                await _context.SaveChangesAsync();

                return CreatedAtAction(nameof(GetCuisine),
                    new { windowId = cuisine.c_WindowId, id = cuisine.dishId, date = cuisine.date },
                    new ApiResponse<Cuisine>
                    {
                        Success = true,
                        Message = "菜品创建成功",
                        Data = cuisine
                    });
            }
            catch (DbUpdateException dbEx)
            {
                return StatusCode(500, new ApiResponse<object>
                {
                    Success = false,
                    Message = $"数据库更新失败: {dbEx.InnerException?.Message ?? dbEx.Message}"
                });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new ApiResponse<object>
                {
                    Success = false,
                    Message = $"创建菜品失败: {ex.Message}"
                });
            }
        }

        // PUT: api/cuisines/5
        // 更新菜品记录
        [HttpPut("{windowId}/{id}/{date}")]
        public async Task<IActionResult> PutCuisine(int windowId, int id, DateTime date, Cuisine cuisine)
        {
            try
            {
                // 验证ID是否匹配
                if (windowId != cuisine.c_WindowId || id != cuisine.dishId || date != cuisine.date)
                {
                    return BadRequest(new ApiResponse<object>
                    {
                        Success = false,
                        Message = "ID不匹配"
                    });
                }

                // 检查记录是否存在
                var existingCuisine = await _context.Cuisines
                    .FirstOrDefaultAsync(c => c.c_WindowId == windowId &&
                                             c.dishId == id &&
                                             c.date == date);

                if (existingCuisine == null)
                {
                    return NotFound(new ApiResponse<object>
                    {
                        Success = false,
                        Message = "菜品记录不存在"
                    });
                }

                // 更新字段
                existingCuisine.name = cuisine.name;
                existingCuisine.sale_price = cuisine.sale_price;
                existingCuisine.sale_amount = cuisine.sale_amount;
                existingCuisine.category = cuisine.category;
                existingCuisine.components = cuisine.components;
                // 注意：c_WindowId, Id, date 是主键，不更新

                await _context.SaveChangesAsync();

                return Ok(new ApiResponse<Cuisine>
                {
                    Success = true,
                    Message = "菜品更新成功",
                    Data = existingCuisine
                });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new ApiResponse<object>
                {
                    Success = false,
                    Message = $"更新菜品失败: {ex.Message}"
                });
            }
        }

        // DELETE: api/cuisines/5
        // 删除菜品记录
        [HttpDelete("{windowId}/{id}/{date}")]
        public async Task<IActionResult> DeleteCuisine(int windowId, int id, DateTime date)
        {
            try
            {
                var cuisine = await _context.Cuisines
                    .FirstOrDefaultAsync(c => c.c_WindowId == windowId &&
                                             c.dishId == id &&
                                             c.date == date);

                if (cuisine == null)
                {
                    return NotFound(new ApiResponse<object>
                    {
                        Success = false,
                        Message = "菜品记录不存在"
                    });
                }

                _context.Cuisines.Remove(cuisine);
                await _context.SaveChangesAsync();

                return Ok(new ApiResponse<object>
                {
                    Success = true,
                    Message = "菜品删除成功"
                });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new ApiResponse<object>
                {
                    Success = false,
                    Message = $"删除菜品失败: {ex.Message}"
                });
            }
        }

        // GET: api/cuisines/statistics/daily
        // 获取每日菜品销售统计
        [HttpGet("statistics/daily")]
        public async Task<ActionResult> GetDailyStatistics([FromQuery] DateTime? startDate, [FromQuery] DateTime? endDate)
        {
            try
            {
                var query = _context.Cuisines.AsQueryable();

                if (startDate.HasValue)
                    query = query.Where(c => c.date >= startDate.Value);
                if (endDate.HasValue)
                    query = query.Where(c => c.date <= endDate.Value);

                var dailyStats = await query
                    .GroupBy(c => c.date)
                    .Select(g => new
                    {
                        Date = g.Key,
                        TotalRevenue = g.Sum(c => c.sale_price * c.sale_amount),
                        TotalSales = g.Sum(c => c.sale_amount),
                        DishCount = g.Select(c => c.name).Distinct().Count(),
                        TopDish = g.GroupBy(c => c.name)
                                   .OrderByDescending(g2 => g2.Sum(c => c.sale_amount))
                                   .Select(g2 => g2.Key)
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
    }
}

