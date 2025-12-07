using System.ComponentModel.DataAnnotations;

namespace WebAppMvc.Models
{
    public class Categorie
    {
        [Key]
        public int Id { get; set; }

        [Required(ErrorMessage = "Le nom est requis")]
        [StringLength(100)]
        public string Nom { get; set; } = string.Empty;

        [StringLength(500)]
        public string? Description { get; set; }

        public DateTime DateCreation { get; set; } = DateTime.Now;

        // Navigation property - Une catégorie peut avoir plusieurs produits
        public virtual ICollection<Produit> Produits { get; set; } = new List<Produit>();
    }
}
