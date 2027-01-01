using System;
using System.Collections.Generic;
using GestorInventario.Domain.Models;
using Microsoft.EntityFrameworkCore;

namespace GestorInventario.Infrastructure.Data;

public partial class GestorInventarioContext : DbContext
{
    public GestorInventarioContext(DbContextOptions<GestorInventarioContext> options)
        : base(options)
    {
    }

    public virtual DbSet<DetalleOrdenCompra> DetalleOrdenCompra { get; set; }

    public virtual DbSet<DetallePedido> DetallePedido { get; set; }

    public virtual DbSet<LogRembolso> LogRembolso { get; set; }

    public virtual DbSet<MensajesOrdenCompra> MensajesOrdenCompra { get; set; }

    public virtual DbSet<Moneda> Moneda { get; set; }

    public virtual DbSet<Notificacion> Notificacion { get; set; }

    public virtual DbSet<OrdenesCompra> OrdenesCompra { get; set; }

    public virtual DbSet<PayPalPaymentCaptures> PayPalPaymentCaptures { get; set; }

    public virtual DbSet<PayPalPaymentDetails> PayPalPaymentDetails { get; set; }

    public virtual DbSet<PayPalPaymentItems> PayPalPaymentItems { get; set; }

    public virtual DbSet<PayPalPaymentRefunds> PayPalPaymentRefunds { get; set; }

    public virtual DbSet<PayPalPaymentShipping> PayPalPaymentShipping { get; set; }

    public virtual DbSet<Pedidos> Pedidos { get; set; }

    public virtual DbSet<PlanDetails> PlanDetails { get; set; }

    public virtual DbSet<Productos> Productos { get; set; }

    public virtual DbSet<Proveedores> Proveedores { get; set; }

    public virtual DbSet<RegistroIntentoAcceso> RegistroIntentoAcceso { get; set; }

    public virtual DbSet<Roles> Roles { get; set; }

    public virtual DbSet<SubscriptionDetails> SubscriptionDetails { get; set; }

    public virtual DbSet<UserSubscription> UserSubscription { get; set; }

    public virtual DbSet<Usuarios> Usuarios { get; set; }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<DetalleOrdenCompra>(entity =>
        {
            entity.HasIndex(e => e.IdOrdenCompra, "IX_DetalleOrdenCompra_IdOrdenCompra");

            entity.HasIndex(e => e.IdProducto, "IX_DetalleOrdenCompra_IdProducto");

            entity.Property(e => e.CostoUnitario).HasColumnType("decimal(18, 2)");
            entity.Property(e => e.Subtotal).HasColumnType("decimal(18, 2)");

            entity.HasOne(d => d.IdOrdenCompraNavigation).WithMany(p => p.DetalleOrdenCompra)
                .HasForeignKey(d => d.IdOrdenCompra)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_DetalleOrdenCompra_OrdenesCompra");

            entity.HasOne(d => d.IdProductoNavigation).WithMany(p => p.DetalleOrdenCompra)
                .HasForeignKey(d => d.IdProducto)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_DetalleOrdenCompra_Productos");
        });

        modelBuilder.Entity<DetallePedido>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK__DetalleP__3214EC07A64B3C50");

            entity.HasIndex(e => e.PedidoId, "IX_DetallePedido_PedidoId");

            entity.HasIndex(e => e.ProductoId, "IX_DetallePedido_ProductoId");

            entity.HasOne(d => d.Pedido).WithMany(p => p.DetallePedido)
                .HasForeignKey(d => d.PedidoId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK__DetallePe__Pedid__3CDEFCE5");

            entity.HasOne(d => d.Producto).WithMany(p => p.DetallePedido)
                .HasForeignKey(d => d.ProductoId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK__DetallePe__Produ__65370702");
        });

        modelBuilder.Entity<LogRembolso>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK__LogRembo__3214EC07F76A10D0");

            entity.Property(e => e.Currency)
                .HasMaxLength(5)
                .IsUnicode(false);
            entity.Property(e => e.EmailCliente)
                .HasMaxLength(100)
                .IsUnicode(false);
            entity.Property(e => e.EstadoRembolso)
                .HasMaxLength(100)
                .IsUnicode(false);
            entity.Property(e => e.FechaCreacion)
                .HasDefaultValueSql("(getdate())")
                .HasColumnType("datetime");
            entity.Property(e => e.FechaRembolso).HasColumnType("datetime");
            entity.Property(e => e.MontoRembolsado).HasColumnType("decimal(18, 2)");
            entity.Property(e => e.MotivoRembolso)
                .HasMaxLength(255)
                .IsUnicode(false);
            entity.Property(e => e.NombreCliente)
                .HasMaxLength(100)
                .IsUnicode(false);
            entity.Property(e => e.NumeroPedido)
                .HasMaxLength(100)
                .IsUnicode(false);
            entity.Property(e => e.RefundIdPayPal)
                .HasMaxLength(20)
                .IsUnicode(false);
            entity.Property(e => e.TipoRembolso)
                .HasMaxLength(20)
                .IsUnicode(false);
        });

        modelBuilder.Entity<MensajesOrdenCompra>(entity =>
        {
            entity.HasIndex(e => e.IdOrdenCompra, "IX_MensajesOrdenCompra_IdOrdenCompra");

            entity.Property(e => e.FechaCreacion)
                .HasDefaultValueSql("(getdate())", "DF_MensajesOrdenCompra_FechaCreacion")
                .HasColumnType("datetime");
            entity.Property(e => e.Texto).HasMaxLength(1000);

            entity.HasOne(d => d.IdOrdenCompraNavigation).WithMany(p => p.MensajesOrdenCompra)
                .HasForeignKey(d => d.IdOrdenCompra)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_MensajesOrdenCompra_OrdenesCompra");

            entity.HasOne(d => d.IdUsuarioAutorNavigation).WithMany(p => p.MensajesOrdenCompra)
                .HasForeignKey(d => d.IdUsuarioAutor)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_MensajesOrdenCompra_Usuarios");
        });

        modelBuilder.Entity<Moneda>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK__Moneda__3214EC0783509138");

            entity.Property(e => e.Codigo)
                .HasMaxLength(100)
                .IsUnicode(false);
            entity.Property(e => e.Nombre)
                .HasMaxLength(100)
                .IsUnicode(false);
        });

        modelBuilder.Entity<Notificacion>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK__tmp_ms_x__3214EC077EE9AF45");

            entity.Property(e => e.FechaCreacion).HasColumnType("datetime");
            entity.Property(e => e.Mensaje)
                .HasMaxLength(100)
                .IsUnicode(false);
            entity.Property(e => e.Tipo)
                .HasMaxLength(100)
                .IsUnicode(false);
            entity.Property(e => e.Titulo)
                .HasMaxLength(100)
                .IsUnicode(false);

            entity.HasOne(d => d.Usuario).WithMany(p => p.Notificacion)
                .HasForeignKey(d => d.UsuarioId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_UsuarioId");
        });

        modelBuilder.Entity<OrdenesCompra>(entity =>
        {
            entity.HasIndex(e => new { e.IdProveedor, e.Estado }, "IX_OrdenesCompra_IdProveedor_Estado");

            entity.HasIndex(e => e.IdUsuarioCreador, "IX_OrdenesCompra_IdUsuarioCreador");

            entity.HasIndex(e => e.NumeroOrden, "UX_OrdenesCompra_NumeroOrden").IsUnique();

            entity.Property(e => e.ComentarioRespuestaProveedor).HasMaxLength(500);
            entity.Property(e => e.Currency)
                .HasMaxLength(10)
                .HasDefaultValue("EUR", "DF_OrdenesCompra_Currency");
            entity.Property(e => e.Estado).HasMaxLength(30);
            entity.Property(e => e.FechaCreacion)
                .HasDefaultValueSql("(getdate())", "DF_OrdenesCompra_FechaCreacion")
                .HasColumnType("datetime");
            entity.Property(e => e.FechaModificacion).HasColumnType("datetime");
            entity.Property(e => e.FechaOrden)
                .HasDefaultValueSql("(getdate())", "DF_OrdenesCompra_FechaOrden")
                .HasColumnType("datetime");
            entity.Property(e => e.FechaRecepcion).HasColumnType("datetime");
            entity.Property(e => e.FechaRespuestaProveedor).HasColumnType("datetime");
            entity.Property(e => e.Iva).HasColumnType("decimal(18, 2)");
            entity.Property(e => e.Notas).HasMaxLength(500);
            entity.Property(e => e.NumeroOrden).HasMaxLength(20);
            entity.Property(e => e.RespuestaProveedor).HasMaxLength(30);
            entity.Property(e => e.Subtotal).HasColumnType("decimal(18, 2)");
            entity.Property(e => e.Total).HasColumnType("decimal(18, 2)");

            entity.HasOne(d => d.IdProveedorNavigation).WithMany(p => p.OrdenesCompra)
                .HasForeignKey(d => d.IdProveedor)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_OrdenesCompra_Proveedores");

            entity.HasOne(d => d.IdUsuarioCreadorNavigation).WithMany(p => p.OrdenesCompra)
                .HasForeignKey(d => d.IdUsuarioCreador)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_OrdenesCompra_Usuarios");
        });

        modelBuilder.Entity<PayPalPaymentCaptures>(entity =>
        {
            entity.HasIndex(e => e.PaymentId, "IX_PayPalPaymentCaptures_PaymentId");

            entity.HasIndex(e => e.PedidoId, "IX_PayPalPaymentCaptures_PedidoId");

            entity.Property(e => e.Amount).HasColumnType("decimal(10, 2)");
            entity.Property(e => e.CaptureId)
                .HasMaxLength(50)
                .IsUnicode(false);
            entity.Property(e => e.CreateTime)
                .HasDefaultValueSql("(getutcdate())")
                .HasColumnType("datetime");
            entity.Property(e => e.Currency)
                .HasMaxLength(10)
                .IsUnicode(false);
            entity.Property(e => e.DisputeCategories)
                .HasMaxLength(255)
                .IsUnicode(false)
                .HasDefaultValue("PENDING_SYNC");
            entity.Property(e => e.ExchangeRate).HasColumnType("decimal(20, 10)");
            entity.Property(e => e.PaymentId)
                .HasMaxLength(50)
                .IsUnicode(false);
            entity.Property(e => e.ProtectionEligibility)
                .HasMaxLength(255)
                .IsUnicode(false)
                .HasDefaultValue("PENDING_SYNC");
            entity.Property(e => e.ReceivableAmount).HasColumnType("decimal(10, 2)");
            entity.Property(e => e.ReceivableCurrency)
                .HasMaxLength(100)
                .IsUnicode(false)
                .HasDefaultValue("PENDING_SYNC");
            entity.Property(e => e.StatusCapture)
                .HasMaxLength(20)
                .IsUnicode(false)
                .HasDefaultValue("PENDING_SYNC");
            entity.Property(e => e.TransactionFeeAmount).HasColumnType("decimal(10, 2)");
            entity.Property(e => e.TransactionFeeCurrency)
                .HasMaxLength(100)
                .IsUnicode(false)
                .HasDefaultValue("PENDING_SYNC");
            entity.Property(e => e.UpdateTime)
                .HasDefaultValueSql("(getutcdate())")
                .HasColumnType("datetime");

            entity.HasOne(d => d.Payment).WithMany(p => p.PayPalPaymentCaptures)
                .HasForeignKey(d => d.PaymentId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_PayPalPaymentCaptures_Payment");

            entity.HasOne(d => d.Pedido).WithMany(p => p.PayPalPaymentCaptures)
                .HasForeignKey(d => d.PedidoId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_PayPalPaymentCaptures_Pedido");
        });

        modelBuilder.Entity<PayPalPaymentDetails>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK__tmp_ms_x__3213E83F4A2A9234");

            entity.Property(e => e.Id)
                .HasMaxLength(50)
                .IsUnicode(false)
                .HasColumnName("id");
            entity.Property(e => e.AmountCurrency)
                .HasMaxLength(20)
                .IsUnicode(false)
                .HasColumnName("amount_currency");
            entity.Property(e => e.AmountItemTotal)
                .HasColumnType("decimal(10, 2)")
                .HasColumnName("amount_item_total");
            entity.Property(e => e.AmountShipping)
                .HasColumnType("decimal(10, 2)")
                .HasColumnName("amount_shipping");
            entity.Property(e => e.AmountTax)
                .HasColumnType("decimal(10, 2)")
                .HasColumnName("amount_tax");
            entity.Property(e => e.AmountTotal)
                .HasColumnType("decimal(10, 2)")
                .HasColumnName("amount_total");
            entity.Property(e => e.CreateTime)
                .HasDefaultValueSql("(getutcdate())")
                .HasColumnType("datetime")
                .HasColumnName("create_time");
            entity.Property(e => e.Description)
                .HasMaxLength(255)
                .IsUnicode(false)
                .HasColumnName("description");
            entity.Property(e => e.Intent)
                .HasMaxLength(50)
                .IsUnicode(false)
                .HasDefaultValue("PENDING_SYNC")
                .HasColumnName("intent");
            entity.Property(e => e.OrderStatus)
                .HasMaxLength(50)
                .IsUnicode(false)
                .HasDefaultValue("PENDING_SYNC");
            entity.Property(e => e.PayeeEmail)
                .HasMaxLength(100)
                .IsUnicode(false)
                .HasDefaultValue("PENDING_SYNC")
                .HasColumnName("payee_email");
            entity.Property(e => e.PayeeMerchantId)
                .HasMaxLength(100)
                .IsUnicode(false)
                .HasDefaultValue("PENDING_SYNC")
                .HasColumnName("payee_merchant_id");
            entity.Property(e => e.PayerEmail)
                .HasMaxLength(100)
                .IsUnicode(false)
                .HasDefaultValue("PENDING_SYNC")
                .HasColumnName("payer_email");
            entity.Property(e => e.PayerFirstName)
                .HasMaxLength(50)
                .IsUnicode(false)
                .HasDefaultValue("PENDING_SYNC")
                .HasColumnName("payer_first_name");
            entity.Property(e => e.PayerId)
                .HasMaxLength(50)
                .IsUnicode(false)
                .HasDefaultValue("PENDING_SYNC")
                .HasColumnName("payer_id");
            entity.Property(e => e.PayerLastName)
                .HasMaxLength(50)
                .IsUnicode(false)
                .HasDefaultValue("PENDING_SYNC")
                .HasColumnName("payer_last_name");
            entity.Property(e => e.UpdateTime)
                .HasDefaultValueSql("(getutcdate())")
                .HasColumnType("datetime")
                .HasColumnName("update_time");
        });

        modelBuilder.Entity<PayPalPaymentItems>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK__PayPalPa__3213E83F77BE0112");

            entity.HasIndex(e => e.PayPalId, "IX_PayPalPaymentItems_payPal_id");

            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.ItemCurrency)
                .HasMaxLength(10)
                .IsUnicode(false)
                .HasColumnName("item_currency");
            entity.Property(e => e.ItemName)
                .HasMaxLength(100)
                .IsUnicode(false)
                .HasColumnName("item_name");
            entity.Property(e => e.ItemPrice)
                .HasColumnType("decimal(10, 2)")
                .HasColumnName("item_price");
            entity.Property(e => e.ItemQuantity).HasColumnName("item_quantity");
            entity.Property(e => e.ItemSku)
                .HasMaxLength(50)
                .IsUnicode(false)
                .HasColumnName("item_sku");
            entity.Property(e => e.ItemTax)
                .HasColumnType("decimal(10, 2)")
                .HasColumnName("item_tax");
            entity.Property(e => e.PayPalId)
                .HasMaxLength(50)
                .IsUnicode(false)
                .HasColumnName("payPal_id");

            entity.HasOne(d => d.PayPal).WithMany(p => p.PayPalPaymentItems)
                .HasForeignKey(d => d.PayPalId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK__PayPalPay__payPa__6BCEF5F8");
        });

        modelBuilder.Entity<PayPalPaymentRefunds>(entity =>
        {
            entity.HasIndex(e => e.PaymentId, "IX_PayPalPaymentRefunds_PaymentId");

            entity.HasIndex(e => e.PedidoId, "IX_PayPalPaymentRefunds_PedidoId");

            entity.HasIndex(e => e.RefundId, "UX_PayPalPaymentRefunds_RefundId").IsUnique();

            entity.Property(e => e.Amount).HasColumnType("decimal(10, 2)");
            entity.Property(e => e.CreateTime).HasColumnType("datetime");
            entity.Property(e => e.Currency)
                .HasMaxLength(10)
                .IsUnicode(false);
            entity.Property(e => e.NetAmount).HasColumnType("decimal(10, 2)");
            entity.Property(e => e.NoteToPayer).HasMaxLength(500);
            entity.Property(e => e.PaymentId)
                .HasMaxLength(50)
                .IsUnicode(false);
            entity.Property(e => e.PaypalFee).HasColumnType("decimal(10, 2)");
            entity.Property(e => e.RefundId)
                .HasMaxLength(50)
                .IsUnicode(false);
            entity.Property(e => e.Status)
                .HasMaxLength(20)
                .IsUnicode(false);
            entity.Property(e => e.TotalRefundedAmount).HasColumnType("decimal(10, 2)");
            entity.Property(e => e.UpdateTime).HasColumnType("datetime");

            entity.HasOne(d => d.Payment).WithMany(p => p.PayPalPaymentRefunds)
                .HasForeignKey(d => d.PaymentId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_PayPalPaymentRefunds_Payment");

            entity.HasOne(d => d.Pedido).WithMany(p => p.PayPalPaymentRefunds)
                .HasForeignKey(d => d.PedidoId)
                .HasConstraintName("FK_PayPalPaymentRefunds_Pedido");
        });

        modelBuilder.Entity<PayPalPaymentShipping>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK__PayPalPa__3214EC0749B7B91D");

            entity.HasIndex(e => e.PaymentId, "IX_PayPalPaymentShipping_PaymentId");

            entity.Property(e => e.AddressLine1)
                .HasMaxLength(100)
                .IsUnicode(false);
            entity.Property(e => e.City)
                .HasMaxLength(50)
                .IsUnicode(false);
            entity.Property(e => e.CountryCode)
                .HasMaxLength(10)
                .IsUnicode(false);
            entity.Property(e => e.PaymentId)
                .HasMaxLength(50)
                .IsUnicode(false);
            entity.Property(e => e.PostalCode)
                .HasMaxLength(20)
                .IsUnicode(false);
            entity.Property(e => e.RecipientName)
                .HasMaxLength(100)
                .IsUnicode(false);
            entity.Property(e => e.State)
                .HasMaxLength(50)
                .IsUnicode(false);

            entity.HasOne(d => d.Payment).WithMany(p => p.PayPalPaymentShipping)
                .HasForeignKey(d => d.PaymentId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_PayPalPaymentShipping_Payment");
        });

        modelBuilder.Entity<Pedidos>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK__tmp_ms_x__3214EC07480D2CCE");

            entity.HasIndex(e => e.IdUsuario, "IX_Pedidos_IdUsuario");

            entity.Property(e => e.Currency)
                .HasMaxLength(100)
                .IsUnicode(false)
                .HasColumnName("currency");
            entity.Property(e => e.EstadoPedido)
                .HasMaxLength(100)
                .IsUnicode(false);
            entity.Property(e => e.FechaPedido).HasColumnType("datetime");
            entity.Property(e => e.Iva).HasColumnType("decimal(18, 2)");
            entity.Property(e => e.NumeroPedido)
                .HasMaxLength(20)
                .IsUnicode(false);
            entity.Property(e => e.Subtotal).HasColumnType("decimal(18, 2)");
            entity.Property(e => e.Total).HasColumnType("decimal(18, 2)");
            entity.Property(e => e.TrackingNumber)
                .HasMaxLength(100)
                .IsUnicode(false)
                .HasColumnName("trackingNumber");
            entity.Property(e => e.Transportista)
                .HasMaxLength(100)
                .IsUnicode(false);
            entity.Property(e => e.UrlTracking)
                .HasMaxLength(100)
                .IsUnicode(false);

            entity.HasOne(d => d.IdUsuarioNavigation).WithMany(p => p.Pedidos)
                .HasForeignKey(d => d.IdUsuario)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_IdUsuario");
        });

        modelBuilder.Entity<PlanDetails>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK__tmp_ms_x__3214EC0750705EBA");

            entity.HasIndex(e => e.PaypalPlanId, "AK_PlanDetails_PaypalPlanId").IsUnique();

            entity.HasIndex(e => e.PaypalPlanId, "UQ__PlanDeta__C8025F80D0AF9CCD").IsUnique();

            entity.Property(e => e.Id)
                .HasMaxLength(50)
                .IsUnicode(false);
            entity.Property(e => e.CurrencyCode)
                .HasMaxLength(50)
                .IsUnicode(false);
            entity.Property(e => e.Description)
                .HasMaxLength(255)
                .IsUnicode(false);
            entity.Property(e => e.Name)
                .HasMaxLength(100)
                .IsUnicode(false);
            entity.Property(e => e.PaypalPlanId)
                .HasMaxLength(255)
                .IsUnicode(false);
            entity.Property(e => e.ProductId)
                .HasMaxLength(50)
                .IsUnicode(false);
            entity.Property(e => e.RegularFixedPrice).HasColumnType("decimal(10, 2)");
            entity.Property(e => e.RegularIntervalUnit)
                .HasMaxLength(10)
                .IsUnicode(false);
            entity.Property(e => e.SetupFee).HasColumnType("decimal(10, 2)");
            entity.Property(e => e.SetupFeeFailureAction)
                .HasMaxLength(20)
                .IsUnicode(false);
            entity.Property(e => e.Status)
                .HasMaxLength(20)
                .IsUnicode(false);
            entity.Property(e => e.TaxPercentage).HasColumnType("decimal(5, 2)");
            entity.Property(e => e.TrialFixedPrice).HasColumnType("decimal(10, 2)");
            entity.Property(e => e.TrialIntervalUnit)
                .HasMaxLength(10)
                .IsUnicode(false);
        });

        modelBuilder.Entity<Productos>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK__tmp_ms_x__3214EC074C62FFC1");

            entity.HasIndex(e => e.IdProveedor, "IX_Productos_IdProveedor");

            entity.Property(e => e.CodigoBarras)
                .HasMaxLength(20)
                .IsUnicode(false);
            entity.Property(e => e.CodigoBarrasImagen)
                .HasMaxLength(200)
                .IsUnicode(false);
            entity.Property(e => e.CostoPromedio).HasColumnType("decimal(18, 2)");
            entity.Property(e => e.Descripcion)
                .HasMaxLength(200)
                .IsUnicode(false);
            entity.Property(e => e.FechaCreacion)
                .HasDefaultValueSql("(getdate())")
                .HasColumnType("datetime");
            entity.Property(e => e.FechaModificacion)
                .HasDefaultValueSql("(getdate())")
                .HasColumnType("datetime");
            entity.Property(e => e.Imagen).IsUnicode(false);
            entity.Property(e => e.NombreProducto)
                .HasMaxLength(100)
                .IsUnicode(false);
            entity.Property(e => e.Precio).HasColumnType("decimal(18, 2)");
            entity.Property(e => e.TipoCodigoBarras)
                .HasMaxLength(100)
                .IsUnicode(false);

            entity.HasOne(d => d.IdProveedorNavigation).WithMany(p => p.Productos)
                .HasForeignKey(d => d.IdProveedor)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_IdProveedor");
        });

        modelBuilder.Entity<Proveedores>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK__Proveedo__3214EC075BCA4372");

            entity.HasIndex(e => e.IdUsuario, "IX_Proveedores_IdUsuario");

            entity.Property(e => e.Contacto)
                .HasMaxLength(100)
                .IsUnicode(false);
            entity.Property(e => e.Direccion)
                .HasMaxLength(100)
                .IsUnicode(false);
            entity.Property(e => e.NombreProveedor)
                .HasMaxLength(100)
                .IsUnicode(false);

            entity.HasOne(d => d.IdUsuarioNavigation).WithMany(p => p.Proveedores)
                .HasForeignKey(d => d.IdUsuario)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_IdUsuario_Provedor");
        });

        modelBuilder.Entity<RegistroIntentoAcceso>(entity =>
        {
            entity.HasIndex(e => new { e.EmailIntentado, e.IntentoUtc }, "IX_RegistroIntentoAcceso_Email_IntentoUtc");

            entity.Property(e => e.EmailIntentado).HasMaxLength(500);
            entity.Property(e => e.Fase).HasMaxLength(20);
            entity.Property(e => e.IntentoUtc)
                .HasPrecision(3)
                .HasDefaultValueSql("(sysutcdatetime())", "DF_RegistroIntentoAcceso_IntentoUtc");
            entity.Property(e => e.IpOrigen).HasMaxLength(45);
            entity.Property(e => e.MotivoFallo).HasMaxLength(50);
            entity.Property(e => e.UserAgent).HasMaxLength(256);
        });

        modelBuilder.Entity<Roles>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK__Roles__3214EC077E50CB8D");

            entity.Property(e => e.Nombre)
                .HasMaxLength(100)
                .IsUnicode(false);
        });

        modelBuilder.Entity<SubscriptionDetails>(entity =>
        {
            entity.HasKey(e => e.SubscriptionId).HasName("PK__tmp_ms_x__9A2B24BD32070402");

            entity.HasIndex(e => e.PlanId, "IX_SubscriptionDetails_PlanID");

            entity.Property(e => e.SubscriptionId)
                .HasMaxLength(50)
                .IsUnicode(false)
                .HasColumnName("SubscriptionID");
            entity.Property(e => e.FinalPaymentTime).HasColumnType("datetime");
            entity.Property(e => e.LastPaymentAmount).HasColumnType("decimal(10, 2)");
            entity.Property(e => e.LastPaymentCurrency)
                .HasMaxLength(3)
                .IsUnicode(false);
            entity.Property(e => e.LastPaymentTime).HasColumnType("datetime");
            entity.Property(e => e.NextBillingTime).HasColumnType("datetime");
            entity.Property(e => e.OutstandingBalance).HasColumnType("decimal(10, 2)");
            entity.Property(e => e.OutstandingCurrency)
                .HasMaxLength(3)
                .IsUnicode(false);
            entity.Property(e => e.PayerId)
                .HasMaxLength(50)
                .IsUnicode(false)
                .HasColumnName("PayerID");
            entity.Property(e => e.PlanId)
                .HasMaxLength(255)
                .IsUnicode(false)
                .HasColumnName("PlanID");
            entity.Property(e => e.StartTime).HasColumnType("datetime");
            entity.Property(e => e.Status)
                .HasMaxLength(20)
                .IsUnicode(false);
            entity.Property(e => e.StatusUpdateTime).HasColumnType("datetime");
            entity.Property(e => e.SubscriberEmail)
                .HasMaxLength(100)
                .IsUnicode(false);
            entity.Property(e => e.SubscriberName)
                .HasMaxLength(100)
                .IsUnicode(false);
            entity.Property(e => e.TrialFixedPrice).HasColumnType("decimal(10, 2)");
            entity.Property(e => e.TrialIntervalUnit)
                .HasMaxLength(10)
                .IsUnicode(false);

            entity.HasOne(d => d.Plan).WithMany(p => p.SubscriptionDetails)
                .HasPrincipalKey(p => p.PaypalPlanId)
                .HasForeignKey(d => d.PlanId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_planId");
        });

        modelBuilder.Entity<UserSubscription>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK__tmp_ms_x__3214EC077E0B3350");

            entity.HasIndex(e => e.SubscriptionId, "IX_UserSubscription_SubscriptionID");

            entity.HasIndex(e => e.UserId, "IX_UserSubscription_UserId");

            entity.Property(e => e.NombreSusbcriptor)
                .HasMaxLength(100)
                .IsUnicode(false);
            entity.Property(e => e.PaypalPlanId)
                .HasMaxLength(255)
                .IsUnicode(false);
            entity.Property(e => e.SubscriptionId)
                .HasMaxLength(50)
                .IsUnicode(false)
                .HasColumnName("SubscriptionID");

            entity.HasOne(d => d.Subscription).WithMany(p => p.UserSubscription)
                .HasForeignKey(d => d.SubscriptionId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_SuscriptionID");

            entity.HasOne(d => d.User).WithMany(p => p.UserSubscription)
                .HasForeignKey(d => d.UserId)
                .HasConstraintName("FK_UserId");
        });

        modelBuilder.Entity<Usuarios>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK__tmp_ms_x__3214EC075EC55856");

            entity.HasIndex(e => e.IdRol, "IX_Usuarios_IdRol");

            entity.Property(e => e.Ciudad)
                .HasMaxLength(50)
                .IsUnicode(false)
                .HasColumnName("ciudad");
            entity.Property(e => e.CodigoPostal)
                .HasMaxLength(5)
                .IsUnicode(false)
                .HasColumnName("codigoPostal");
            entity.Property(e => e.Direccion)
                .HasMaxLength(100)
                .IsUnicode(false);
            entity.Property(e => e.Email)
                .HasMaxLength(500)
                .IsUnicode(false);
            entity.Property(e => e.EmailVerificationToken).HasMaxLength(50);
            entity.Property(e => e.EmailVerificationTokenExpiry)
                .HasColumnType("datetime")
                .HasColumnName("EmailVerificationTokenExpiry ");
            entity.Property(e => e.FechaExpiracionContrasenaTemporal).HasColumnType("datetime");
            entity.Property(e => e.FechaNacimiento).HasColumnType("datetime");
            entity.Property(e => e.FechaRegistro).HasColumnType("datetime");
            entity.Property(e => e.NombreCompleto).IsUnicode(false);
            entity.Property(e => e.Password).HasMaxLength(500);
            entity.Property(e => e.PendingEmail)
                .HasMaxLength(200)
                .IsUnicode(false);
            entity.Property(e => e.Telefono)
                .HasMaxLength(20)
                .IsUnicode(false);
            entity.Property(e => e.TemporaryPassword).IsUnicode(false);

            entity.HasOne(d => d.IdRolNavigation).WithMany(p => p.Usuarios)
                .HasForeignKey(d => d.IdRol)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_IdRol");
        });

        OnModelCreatingPartial(modelBuilder);
    }

    partial void OnModelCreatingPartial(ModelBuilder modelBuilder);
}
