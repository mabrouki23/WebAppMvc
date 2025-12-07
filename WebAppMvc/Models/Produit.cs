using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace WebAppMvc.Models
{
    public class Produit
    {
        [Key]
        public int Id { get; set; }

        [Required(ErrorMessage = "Le nom est requis")]
        [StringLength(200)]
        public string Nom { get; set; } = string.Empty;

        [StringLength(1000)]
        public string? Description { get; set; }

        [Required]
        [Column(TypeName = "decimal(18,2)")]
        [Range(0, 999999.99)]
        public decimal Prix { get; set; }

        [Required]
        public int Stock { get; set; }

        public DateTime DateCreation { get; set; } = DateTime.Now;

        // Foreign Key
        [Required]
        public int CategorieId { get; set; }

        // Navigation property
        [ForeignKey("CategorieId")]
        public virtual Categorie? Categorie { get; set; }
    }
}