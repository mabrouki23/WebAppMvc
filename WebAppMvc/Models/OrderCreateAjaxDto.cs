using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace WebAppMvc.Models
{
    public class OrderItemDto
    {
        public int ProduitId { get; set; }
        public int Quantity { get; set; }
    }

    public class OrderCreateAjaxDto
    {
        [Required]
        public string CustomerName { get; set; } = string.Empty;

        [Required]
        public List<OrderItemDto> Items { get; set; } = new List<OrderItemDto>();
    }
}
