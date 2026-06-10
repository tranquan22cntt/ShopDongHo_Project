using Microsoft.EntityFrameworkCore;

namespace ShopDongHo_Project.Models
{
    public class AppDbContext : DbContext
    {
        public AppDbContext(DbContextOptions<AppDbContext> options) : base(options)
        {
        }

        public DbSet<Product> Products { get; set; }

        public DbSet<User> Users { get; set; }

        public DbSet<ProductReview> ProductReviews { get; set; }

        public DbSet<Order> Orders { get; set; }

        public DbSet<OrderDetail> OrderDetails { get; set; }

        // ===== BẢNG MỚI PHỤC VỤ AI =====

        public DbSet<Brand> Brands { get; set; }

        public DbSet<Category> Categories { get; set; }

        public DbSet<ProductImage> ProductImages { get; set; }

        public DbSet<ChatHistory> ChatHistories { get; set; }

        public DbSet<AiRecommendation> AiRecommendations { get; set; }

        public DbSet<CustomerBehavior> CustomerBehaviors { get; set; }

        public DbSet<Coupon> Coupons { get; set; }

        public DbSet<Wishlist> Wishlists { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            // =====================================================
            // PRODUCT - BRAND
            // =====================================================
            modelBuilder.Entity<Product>()
                .HasOne(p => p.Brand)
                .WithMany(b => b.Products)
                .HasForeignKey(p => p.BrandId)
                .OnDelete(DeleteBehavior.SetNull);

            // =====================================================
            // PRODUCT - CATEGORY
            // =====================================================
            modelBuilder.Entity<Product>()
                .HasOne(p => p.Category)
                .WithMany(c => c.Products)
                .HasForeignKey(p => p.CategoryId)
                .OnDelete(DeleteBehavior.SetNull);

            // =====================================================
            // PRODUCT IMAGE
            // =====================================================
            modelBuilder.Entity<ProductImage>()
                .HasOne(pi => pi.Product)
                .WithMany(p => p.ProductImages)
                .HasForeignKey(pi => pi.ProductId)
                .OnDelete(DeleteBehavior.Cascade);

            // =====================================================
            // PRODUCT REVIEW
            // =====================================================

            modelBuilder.Entity<ProductReview>()
                .HasOne(r => r.Product)
                .WithMany()
                .HasForeignKey(r => r.ProductId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<ProductReview>()
                .HasOne(r => r.User)
                .WithMany()
                .HasForeignKey(r => r.UserId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<ProductReview>()
                .HasOne(r => r.Parent)
                .WithMany(r => r.Replies)
                .HasForeignKey(r => r.ParentId)
                .OnDelete(DeleteBehavior.NoAction);

            // =====================================================
            // CHAT HISTORY
            // =====================================================
            modelBuilder.Entity<ChatHistory>()
                .HasOne(ch => ch.User)
                .WithMany()
                .HasForeignKey(ch => ch.UserId)
                .OnDelete(DeleteBehavior.SetNull);

            // =====================================================
            // AI RECOMMENDATION
            // =====================================================
            modelBuilder.Entity<AiRecommendation>()
                .HasOne(ar => ar.User)
                .WithMany()
                .HasForeignKey(ar => ar.UserId)
                .OnDelete(DeleteBehavior.SetNull);

            modelBuilder.Entity<AiRecommendation>()
                .HasOne(ar => ar.Product)
                .WithMany(p => p.AiRecommendations)
                .HasForeignKey(ar => ar.ProductId)
                .OnDelete(DeleteBehavior.Cascade);

            // =====================================================
            // CUSTOMER BEHAVIOR
            // =====================================================
            modelBuilder.Entity<CustomerBehavior>()
                .HasOne(cb => cb.User)
                .WithMany()
                .HasForeignKey(cb => cb.UserId)
                .OnDelete(DeleteBehavior.SetNull);

            modelBuilder.Entity<CustomerBehavior>()
                .HasOne(cb => cb.Product)
                .WithMany(p => p.CustomerBehaviors)
                .HasForeignKey(cb => cb.ProductId)
                .OnDelete(DeleteBehavior.SetNull);

            // =====================================================
            // WISHLIST
            // =====================================================
            modelBuilder.Entity<Wishlist>()
                .HasOne(w => w.User)
                .WithMany()
                .HasForeignKey(w => w.UserId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<Wishlist>()
                .HasOne(w => w.Product)
                .WithMany(p => p.Wishlists)
                .HasForeignKey(w => w.ProductId)
                .OnDelete(DeleteBehavior.Cascade);

            // =====================================================
            // COUPON
            // =====================================================
            modelBuilder.Entity<Coupon>()
                .HasIndex(c => c.Code)
                .IsUnique();
        }
    }
}