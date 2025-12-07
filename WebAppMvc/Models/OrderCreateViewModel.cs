using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace WebAppMvc.Models
{
    public class OrderCreateViewModel
    {
        [Required]
        [StringLength(200)]
        public string CustomerName { get; set; } = string.Empty;

        public List<OrderItemInput> Items { get; set; } = new List<OrderItemInput>();

        // Optional JSON representation of the cart (used as fallback)
        public string? CartJson { get; set; }
    }

    public class OrderItemInput
    {
        public int ProduitId { get; set; }

        [Range(0, int.MaxValue)]
        public int Quantity { get; set; }
    }
}
