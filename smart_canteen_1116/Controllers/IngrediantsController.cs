// Controllers/IngredientsController.cs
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
    public class IngredientsController : ControllerBase
    {
        private readonly AppDbContext _context;

        public IngredientsController(AppDbContext context)
        {
            _context = context;
        }

        // GET: api/ingredients
        // 获取所有原材料记录
        [HttpGet]
        public async Task<ActionResult<IEnumerable<Ingredient>>> GetIngredients()
        {
            try
            {
                var ingredients = await _context.Ingredients
                    .Include(i => i.Window)
                    .ToListAsync();

                return Ok(new ApiResponse<List<Ingredient>>
                {
                    Success = true,
                    Message = "获取原材料列表成功",
                    Data = ingredients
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

        // GET: api/ingredients/window/5
        // 根据窗口ID获取原材料记录
        [HttpGet("window/{windowId}")]
        public async Task<ActionResult<IEnumerable<Ingredient>>> GetIngredientsByWindow(int windowId)
        {
            try
            {
                var ingredients = await _context.Ingredients
                    .Where(i => i.I_WindowId == windowId)
                    .Include(i => i.Window)
                    .OrderByDescending(i => i.purchase_in)
                    .ToListAsync();

                if (ingredients == null || !ingredients.Any())
                {
                    return Ok(new ApiResponse<List<Ingredient>>
                    {
                        Success = true,
                        Message = "该窗口暂无原材料记录",
                        Data = new List<Ingredient>()
                    });
                }

                // 计算统计数据
                var stats = new
                {
                    totalCount = ingredients.Count,
                    totalCost = ingredients.Sum(i => i.unit_price * i.pamount),
                    totalInventory = ingredients.Sum(i => i.lamount),
                    mostUsed = ingredients
                        .GroupBy(i => i.name)
                        .OrderByDescending(g => g.Sum(i => i.pamount))
                        .Select(g => new { Name = g.Key, Amount = g.Sum(i => i.pamount) })
                        .FirstOrDefault()
                };

                return Ok(new
                {
                    success = true,
                    message = "获取窗口原材料成功",
                    data = ingredients,
                    statistics = stats
                });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new ApiResponse<object>
                {
                    Success = false,
                    Message = $"获取原材料失败: {ex.Message}"
                });
            }
        }

        // GET: api/ingredients/5
        // 获取单个原材料记录（根据复合主键）
        [HttpGet("{windowId}/{id}/{purchaseDate}")]
        public async Task<ActionResult<Ingredient>> GetIngredient(int windowId, int id, DateTime purchaseDate)
        {
            try
            {
                var ingredient = await _context.Ingredients
                    .Include(i => i.Window)
                    .FirstOrDefaultAsync(i => i.I_WindowId == windowId &&
                                             i.Id == id &&
                                             i.purchase_in == purchaseDate);

                if (ingredient == null)
                {
                    return NotFound(new ApiResponse<object>
                    {
                        Success = false,
                        Message = "原材料记录不存在"
                    });
                }

                return Ok(new ApiResponse<Ingredient>
                {
                    Success = true,
                    Message = "获取原材料成功",
                    Data = ingredient
                });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new ApiResponse<object>
                {
                    Success = false,
                    Message = $"获取原材料失败: {ex.Message}"
                });
            }
        }

        // POST: api/ingredients
        // 创建新原材料记录
        [HttpPost]
        public async Task<ActionResult<Ingredient>> PostIngredient(Ingredient ingredient)
        {
            try
            {
                // 验证数据
                if (string.IsNullOrEmpty(ingredient.name))
                {
                    return BadRequest(new ApiResponse<object>
                    {
                        Success = false,
                        Message = "原材料名称不能为空"
                    });
                }

                if (ingredient.pamount <= 0 || ingredient.unit_price <= 0)
                {
                    return BadRequest(new ApiResponse<object>
                    {
                        Success = false,
                        Message = "采购量和单价必须大于0"
                    });
                }

                // 检查窗口是否存在
                var windowExists = await _context.Windows
                    .AnyAsync(w => w.Id == ingredient.I_WindowId);

                if (!windowExists)
                {
                    return BadRequest(new ApiResponse<object>
                    {
                        Success = false,
                        Message = "指定的窗口不存在"
                    });
                }

                // 检查是否已存在相同记录
                var exists = await _context.Ingredients
                    .AnyAsync(i => i.I_WindowId == ingredient.I_WindowId &&
                                  i.Id == ingredient.Id &&
                                  i.purchase_in == ingredient.purchase_in);

                if (exists)
                {
                    return Conflict(new ApiResponse<object>
                    {
                        Success = false,
                        Message = "该原材料记录已存在"
                    });
                }

                // 设置默认库存量（如果未提供）
                if (ingredient.lamount <= 0)
                {
                    ingredient.lamount = ingredient.pamount; // 默认库存等于采购量
                }

                _context.Ingredients.Add(ingredient);
                await _context.SaveChangesAsync();

                return CreatedAtAction(nameof(GetIngredient),
                    new { windowId = ingredient.I_WindowId, id = ingredient.Id, purchaseDate = ingredient.purchase_in },
                    new ApiResponse<Ingredient>
                    {
                        Success = true,
                        Message = "原材料创建成功",
                        Data = ingredient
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
                    Message = $"创建原材料失败: {ex.Message}"
                });
            }
        }

        // PUT: api/ingredients/5
        // 更新原材料记录
        [HttpPut("{windowId}/{id}/{purchaseDate}")]
        public async Task<IActionResult> PutIngredient(int windowId, int id, DateTime purchaseDate, Ingredient ingredient)
        {
            try
            {
                // 验证ID是否匹配
                if (windowId != ingredient.I_WindowId || id != ingredient.Id || purchaseDate != ingredient.purchase_in)
                {
                    return BadRequest(new ApiResponse<object>
                    {
                        Success = false,
                        Message = "ID不匹配"
                    });
                }

                // 检查记录是否存在
                var existingIngredient = await _context.Ingredients
                    .FirstOrDefaultAsync(i => i.I_WindowId == windowId &&
                                             i.Id == id &&
                                             i.purchase_in == purchaseDate);

                if (existingIngredient == null)
                {
                    return NotFound(new ApiResponse<object>
                    {
                        Success = false,
                        Message = "原材料记录不存在"
                    });
                }

                // 更新字段
                existingIngredient.name = ingredient.name;
                existingIngredient.pamount = ingredient.pamount;
                existingIngredient.unit_price = ingredient.unit_price;
                existingIngredient.lamount = ingredient.lamount;
                // 注意：I_WindowId, Id, purchase_in 是主键，不更新

                await _context.SaveChangesAsync();

                return Ok(new ApiResponse<Ingredient>
                {
                    Success = true,
                    Message = "原材料更新成功",
                    Data = existingIngredient
                });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new ApiResponse<object>
                {
                    Success = false,
                    Message = $"更新原材料失败: {ex.Message}"
                });
            }
        }

        // DELETE: api/ingredients/5
        // 删除原材料记录
        [HttpDelete("{windowId}/{id}/{purchaseDate}")]
        public async Task<IActionResult> DeleteIngredient(int windowId, int id, DateTime purchaseDate)
        {
            try
            {
                var ingredient = await _context.Ingredients
                    .FirstOrDefaultAsync(i => i.I_WindowId == windowId &&
                                             i.Id == id &&
                                             i.purchase_in == purchaseDate);

                if (ingredient == null)
                {
                    return NotFound(new ApiResponse<object>
                    {
                        Success = false,
                        Message = "原材料记录不存在"
                    });
                }

                _context.Ingredients.Remove(ingredient);
                await _context.SaveChangesAsync();

                return Ok(new ApiResponse<object>
                {
                    Success = true,
                    Message = "原材料删除成功"
                });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new ApiResponse<object>
                {
                    Success = false,
                    Message = $"删除原材料失败: {ex.Message}"
                });
            }
        }

        // GET: api/ingredients/statistics/inventory
        // 获取库存统计
        [HttpGet("statistics/inventory")]
        public async Task<ActionResult> GetInventoryStatistics()
        {
            try
            {
                var inventoryStats = await _context.Ingredients
                    .GroupBy(i => i.name)
                    .Select(g => new
                    {
                        Name = g.Key,
                        TotalPurchased = g.Sum(i => i.pamount),
                        TotalCost = g.Sum(i => i.unit_price * i.pamount),
                        CurrentInventory = g.Sum(i => i.lamount),
                        AvgUnitPrice = g.Average(i => i.unit_price),
                        LastPurchase = g.Max(i => i.purchase_in)
                    })
                    .Where(s => s.CurrentInventory > 0) // 只显示有库存的
                    .OrderByDescending(s => s.CurrentInventory)
                    .ToListAsync();

                var totalInventoryValue = inventoryStats.Sum(s => s.CurrentInventory * s.AvgUnitPrice);

                return Ok(new
                {
                    success = true,
                    message = "获取库存统计成功",
                    data = new
                    {
                        Statistics = inventoryStats,
                        Summary = new
                        {
                            TotalItems = inventoryStats.Count,
                            TotalInventoryValue = totalInventoryValue,
                            LowInventoryItems = inventoryStats.Where(s => s.CurrentInventory < 10).Count()
                        }
                    }
                });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new ApiResponse<object>
                {
                    Success = false,
                    Message = $"获取库存统计失败: {ex.Message}"
                });
            }
        }

        // POST: api/ingredients/consume
        // 消耗原材料（更新库存）
        [HttpPost("consume")]
        public async Task<ActionResult> ConsumeIngredient([FromBody] ConsumeRequest request)
        {
            try
            {
                // 查找指定名称的原材料
                var ingredients = await _context.Ingredients
                    .Where(i => i.name == request.IngredientName && i.lamount > 0)
                    .OrderBy(i => i.purchase_in) // 先进先出原则
                    .ToListAsync();

                if (!ingredients.Any())
                {
                    return NotFound(new ApiResponse<object>
                    {
                        Success = false,
                        Message = $"未找到原材料 '{request.IngredientName}' 或库存已空"
                    });
                }

                float remainingAmount = request.Amount;
                var consumedFrom = new List<object>();

                foreach (var ingredient in ingredients)
                {
                    if (remainingAmount <= 0) break;

                    float consumeFromThis = Math.Min(ingredient.lamount, remainingAmount);
                    ingredient.lamount -= consumeFromThis;
                    remainingAmount -= consumeFromThis;

                    consumedFrom.Add(new
                    {
                        Id = ingredient.Id,
                        PurchaseDate = ingredient.purchase_in,
                        ConsumedAmount = consumeFromThis,
                        RemainingStock = ingredient.lamount
                    });
                }

                if (remainingAmount > 0)
                {
                    return BadRequest(new ApiResponse<object>
                    {
                        Success = false,
                        Message = $"原材料 '{request.IngredientName}' 库存不足，还缺 {remainingAmount} 单位"
                    });
                }

                await _context.SaveChangesAsync();

                return Ok(new
                {
                    success = true,
                    message = $"成功消耗 {request.Amount} 单位 '{request.IngredientName}'",
                    details = consumedFrom
                });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new ApiResponse<object>
                {
                    Success = false,
                    Message = $"消耗原材料失败: {ex.Message}"
                });
            }
        }
    }

    // 消耗请求的DTO
    public class ConsumeRequest
    {
        public string IngredientName { get; set; }
        public float Amount { get; set; }
        public string Reason { get; set; } // 可选：消耗原因
    }
}






