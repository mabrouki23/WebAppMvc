using Microsoft.EntityFrameworkCore;
using System.Collections.Generic;
using System.Reflection.Emit;

namespace WebAppMvc.Models
{
    public class ApplicationDbContext : DbContext
    {
        public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
            : base(options)
        {
        }

        public DbSet<Categorie> Categories { get; set; }
        public DbSet<Produit> Produits { get; set; }
        public DbSet<Order> Orders { get; set; }
        public DbSet<OrderItem> OrderItems { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            // Configuration de la relation
            modelBuilder.Entity<Produit>()
                .HasOne(p => p.Categorie)
                .WithMany(c => c.Produits)
                .HasForeignKey(p => p.CategorieId)
                .OnDelete(DeleteBehavior.Restrict); // Empêche la suppression en cascade

            // Order -> OrderItems
            modelBuilder.Entity<OrderItem>()
                .HasOne(oi => oi.Order)
                .WithMany(o => o.OrderItems)
                .HasForeignKey(oi => oi.OrderId)
                .OnDelete(DeleteBehavior.Cascade);

            // OrderItem -> Produit
            modelBuilder.Entity<OrderItem>()
                .HasOne(oi => oi.Produit)
                .WithMany()
                .HasForeignKey(oi => oi.ProduitId)
                .OnDelete(DeleteBehavior.Restrict);

            // Données initiales (seed data)
            modelBuilder.Entity<Categorie>().HasData(
                new Categorie { Id = 1, Nom = "Electronique", Description = "Produits electroniques", DateCreation = DateTime.Now },
                new Categorie { Id = 2, Nom = "Vetements", Description = "Vetements et accessoires", DateCreation = DateTime.Now },
                new Categorie { Id = 3, Nom = "Alimentation", Description = "Produits alimentaires", DateCreation = DateTime.Now }
            );

            modelBuilder.Entity<Produit>().HasData(
                new Produit { Id = 1, Nom = "Ordinateur portable", Description = "PC portable 15 pouces", Prix = 799.99m, Stock = 10, CategorieId = 1, DateCreation = DateTime.Now },
                new Produit { Id = 2, Nom = "T-Shirt", Description = "T-shirt en coton", Prix = 29.99m, Stock = 50, CategorieId = 2, DateCreation = DateTime.Now },
                new Produit { Id = 3, Nom = "Souris sans fil", Description = "Souris ergonomique", Prix = 19.99m, Stock = 25, CategorieId = 1, DateCreation = DateTime.Now }
            );

            modelBuilder.Entity<Order>().HasData(
                new Order { Id = 1, CustomerName = "Alice", OrderDate = DateTime.Now, Total = 829.98m },
                new Order { Id = 2, CustomerName = "Bob", OrderDate = DateTime.Now, Total = 29.99m }
            );

            modelBuilder.Entity<OrderItem>().HasData(
                new OrderItem { Id = 1, OrderId = 1, ProduitId = 1, Quantity = 1, Price = 799.99m },
                new OrderItem { Id = 2, OrderId = 1, ProduitId = 3, Quantity = 1, Price = 19.99m },
                new OrderItem { Id = 3, OrderId = 2,ProduitId = 2, Quantity = 1, Price = 29.99m }
            );
        }
    }
}
