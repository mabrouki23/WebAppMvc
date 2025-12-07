using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using WebAppMvc.Models;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Hosting;
using System.Text.Json;
using System.Collections.Generic;

namespace WebAppMvc.Controllers
{
    public class OrdersController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly ILogger<OrdersController> _logger;
        private readonly IHostEnvironment _env;

        public OrdersController(ApplicationDbContext context, ILogger<OrdersController> logger, IHostEnvironment env)
        {
            _context = context;
            _logger = logger;
            _env = env;
        }

        // GET: Orders
        public async Task<IActionResult> Index()
        {
            return View(await _context.Orders.ToListAsync());
        }

        // GET: Orders/Details/5
        public async Task<IActionResult> Details(int? id)
        {
            if (id == null) return NotFound();

            var order = await _context.Orders
                .Include(o => o.OrderItems)
                .ThenInclude(oi => oi.Produit)
                .FirstOrDefaultAsync(o => o.Id == id);

            if (order == null) return NotFound();

            return View(order);
        }

        // GET: Orders/Create
        public async Task<IActionResult> Create()
        {
            var produits = await _context.Produits.ToListAsync();
            ViewData["Produits"] = produits;
            return View();
        }

        // POST: Orders/Create
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(OrderCreateViewModel vm)
        {
            _logger.LogInformation("Create(Order) called");
            if (vm == null)
            {
                _logger.LogWarning("OrderCreateViewModel is null");
                ModelState.AddModelError(string.Empty, "Données de commande manquantes.");
                ViewData["Produits"] = await _context.Produits.ToListAsync();
                return View(vm);
            }

            // Read and log raw form to help debug binding issues
            if (Request.HasFormContentType)
            {
                try
                {
                    var form = await Request.ReadFormAsync();
                    var entries = new List<string>();
                    foreach (var key in form.Keys)
                    {
                        entries.Add($"{key}={string.Join(",", form[key])}");
                    }
                    var dump = string.Join("\n", entries);
                    _logger.LogInformation("Form payload:\n{Dump}", dump);
                    if (_env.IsDevelopment())
                    {
                        ViewData["FormDump"] = dump;
                    }
                }
                catch (System.Exception ex)
                {
                    _logger.LogWarning(ex, "Failed to read form payload");
                }
            }

            // Fallback: if model binder didn't populate Items, try parsing CartJson
            if ((vm.Items == null || vm.Items.Count == 0) && !string.IsNullOrEmpty(vm.CartJson))
            {
                try
                {
                    var parsed = JsonSerializer.Deserialize<List<Dictionary<string, int>>>(vm.CartJson);
                    if (parsed != null)
                    {
                        vm.Items = parsed.Select(d => new OrderItemInput { ProduitId = d.GetValueOrDefault("produitId", 0), Quantity = d.GetValueOrDefault("quantity", 0) }).ToList();
                        _logger.LogInformation("Parsed CartJson into Items: {Count}", vm.Items.Count);
                    }
                }
                catch (System.Exception ex)
                {
                    _logger.LogWarning(ex, "Failed to parse CartJson");
                }
            }

            _logger.LogInformation("CustomerName: {CustomerName}", vm.CustomerName);
            if (vm.Items == null)
            {
                _logger.LogWarning("vm.Items is null - no quantities posted");
                ModelState.AddModelError(string.Empty, "Aucun article n'a été envoyé. Assurez-vous d'utiliser le formulaire fourni.");
                ViewData["Produits"] = await _context.Produits.ToListAsync();
                return View(vm);
            }

            _logger.LogInformation("Items count: {Count}", vm.Items.Count);
            foreach (var itdbg in vm.Items)
            {
                _logger.LogDebug("Item - ProduitId: {ProduitId}, Quantity: {Quantity}", itdbg.ProduitId, itdbg.Quantity);
            }

            if (!ModelState.IsValid)
            {
                ViewData["Produits"] = await _context.Produits.ToListAsync();
                return View(vm);
            }

            // Filter out zero quantity items
            var items = vm.Items.Where(i => i.Quantity > 0).ToList();
            if (!items.Any())
            {
                ModelState.AddModelError(string.Empty, "Au moins un produit avec une quantité supérieure à 0 est requis.");
                ViewData["Produits"] = await _context.Produits.ToListAsync();
                return View(vm);
            }

            // Load produits and validate stock
            var produitIds = items.Select(i => i.ProduitId).Distinct().ToList();
            var produits = await _context.Produits.Where(p => produitIds.Contains(p.Id)).ToListAsync();

            foreach (var it in items)
            {
                var p = produits.FirstOrDefault(pp => pp.Id == it.ProduitId);
                if (p == null)
                {
                    ModelState.AddModelError(string.Empty, $"Produit avec Id {it.ProduitId} introuvable.");
                    _logger.LogWarning("Produit introuvable: {ProduitId}", it.ProduitId);
                }
                else if (it.Quantity > p.Stock)
                {
                    ModelState.AddModelError(string.Empty, $"Stock insuffisant pour {p.Nom}. Stock disponible: {p.Stock}.");
                    _logger.LogWarning("Stock insuffisant pour produit {ProduitId}. Requested: {Requested}, Available: {Stock}", p.Id, it.Quantity, p.Stock);
                }
            }

            if (!ModelState.IsValid)
            {
                ViewData["Produits"] = produits;
                return View(vm);
            }

            // Use execution strategy to support retries for transient failures when using explicit transactions
            var strategy = _context.Database.CreateExecutionStrategy();
            int createdOrderId = 0;
            try
            {
                await strategy.ExecuteAsync(async () =>
                {
                    using var transaction = await _context.Database.BeginTransactionAsync();

                    // Create order
                    var order = new Order
                    {
                        CustomerName = vm.CustomerName,
                        OrderDate = DateTime.Now,
                        Total = 0m
                    };

                    _context.Orders.Add(order);
                    await _context.SaveChangesAsync(); // get order.Id

                    decimal total = 0m;
                    foreach (var it in items)
                    {
                        var p = produits.First(pp => pp.Id == it.ProduitId);
                        var price = p.Prix;
                        var orderItem = new OrderItem
                        {
                            OrderId = order.Id,
                            ProduitId = p.Id,
                            Quantity = it.Quantity,
                            Price = price
                        };

                        _context.OrderItems.Add(orderItem);

                        // Update product stock
                        p.Stock -= it.Quantity;
                        _context.Produits.Update(p);

                        total += price * it.Quantity;
                    }

                    order.Total = total;
                    _context.Orders.Update(order);

                    await _context.SaveChangesAsync();

                    await transaction.CommitAsync();

                    createdOrderId = order.Id;
                });

                _logger.LogInformation("Order {OrderId} created with total", createdOrderId);
                return RedirectToAction(nameof(Details), new { id = createdOrderId });
            }
            catch (System.Exception ex)
            {
                _logger.LogError(ex, "Error creating order");

                var message = _env.IsDevelopment() ? ex.GetBaseException().Message : "Erreur lors de la création de la commande.";
                ModelState.AddModelError(string.Empty, message);
                ViewData["Produits"] = await _context.Produits.ToListAsync();
                return View(vm);
            }
        }

        // POST: Orders/CreateAjax
        [HttpPost]
        [Route("/Orders/CreateAjax")]
        public async Task<IActionResult> CreateAjax([FromBody] OrderCreateAjaxDto dto)
        {
            _logger.LogInformation("CreateAjax called");
            try
            {
                _logger.LogDebug("Payload: {Payload}", JsonSerializer.Serialize(dto));

                if (dto == null)
                    return BadRequest(new { error = "Payload is null" });

                if (!ModelState.IsValid)
                {
                    _logger.LogWarning("ModelState invalid: {ModelState}", ModelState);
                    return BadRequest(ModelState);
                }

                // validate items
                var items = dto.Items?.Where(i => i.Quantity > 0).ToList() ?? new List<OrderItemDto>();
                if (!items.Any())
                    return BadRequest(new { error = "No items." });

                var produitIds = items.Select(i => (int?)i.ProduitId).Distinct().ToList();
                var produits = await _context.Produits.Where(p => produitIds.Contains(p.Id)).ToListAsync();

                var errors = new List<string>();
                foreach (var it in items)
                {
                    var p = produits.FirstOrDefault(pp => pp.Id == it.ProduitId);
                    if (p == null) errors.Add($"Produit {it.ProduitId} introuvable");
                    else if (it.Quantity > p.Stock) errors.Add($"Stock insuffisant pour {p.Nom}");
                }
                if (errors.Any())
                {
                    _logger.LogWarning("Validation errors: {Errors}", string.Join(";", errors));
                    return BadRequest(new { errors });
                }

                var strategy = _context.Database.CreateExecutionStrategy();
                int createdOrderId = 0;
                await strategy.ExecuteAsync(async () =>
                {
                    using var tx = await _context.Database.BeginTransactionAsync();
                    var order = new Order { CustomerName = dto.CustomerName, OrderDate = DateTime.Now, Total = 0m };
                    _context.Orders.Add(order);
                    await _context.SaveChangesAsync();
                    decimal total = 0m;
                    foreach (var it in items)
                    {
                        var p = produits.First(pp => pp.Id == it.ProduitId);
                        _context.OrderItems.Add(new OrderItem { OrderId = order.Id, ProduitId = p.Id, Quantity = it.Quantity, Price = p.Prix });
                        p.Stock -= it.Quantity;
                        _context.Produits.Update(p);
                        total += p.Prix * it.Quantity;
                    }
                    order.Total = total;
                    _context.Orders.Update(order);
                    await _context.SaveChangesAsync();
                    await tx.CommitAsync();
                    createdOrderId = order.Id;
                });

                _logger.LogInformation("Order created {OrderId}", createdOrderId);
                return Ok(new { orderId = createdOrderId });
            }
            catch (System.Exception ex)
            {
                _logger.LogError(ex, "CreateAjax failed");
                var message = _env.IsDevelopment() ? ex.GetBaseException().Message : "Erreur lors de la création de la commande.";
                return StatusCode(500, new { error = message });
            }
        }

        // GET: Orders/Delete/5
        public async Task<IActionResult> Delete(int? id)
        {
            if (id == null) return NotFound();

            var order = await _context.Orders.FindAsync(id);
            if (order == null) return NotFound();

            return View(order);
        }

        // POST: Orders/Delete/5
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(int id)
        {
            var order = await _context.Orders
                .Include(o => o.OrderItems)
                .ThenInclude(oi => oi.Produit)
                .FirstOrDefaultAsync(o => o.Id == id);

            if (order != null)
            {
                // Restore stock
                foreach (var oi in order.OrderItems)
                {
                    if (oi.Produit != null)
                    {
                        oi.Produit.Stock += oi.Quantity;
                        _context.Produits.Update(oi.Produit);
                    }
                }

                _context.OrderItems.RemoveRange(order.OrderItems);
                _context.Orders.Remove(order);
                await _context.SaveChangesAsync();
            }
            return RedirectToAction(nameof(Index));
        }
    }
}
