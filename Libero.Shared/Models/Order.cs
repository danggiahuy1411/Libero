using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Libero.Shared.Models
{
    [Table("Orders")]
    public class Order
    {
        [Key]
        public int Id { get; set; }
        public Guid? CounterToken { get; set; }
        public int? ShiftId { get; set; }
        public decimal? CashTendered { get; set; }
        public int? CustomerId { get; set; }

        [ForeignKey(nameof(CustomerId))]
        public virtual User? Customer { get; set; }

        public int? ProcessedByStaffId { get; set; }

        [ForeignKey(nameof(ProcessedByStaffId))]
        public virtual User? ProcessedByStaff { get; set; }

        [MaxLength(100)]
        public string? ReceiverName { get; set; }

        [MaxLength(20)]
        public string PaymentMethod { get; set; } = "COD";

        public decimal RefundAmount { get; set; }
        public bool Damaged { get; set; }
        public bool Express { get; set; }
        public decimal ShippingFee { get; set; }
        public decimal Discount { get; set; }
        [MaxLength(20)] public string? Coupon { get; set; }
        public string? PaymentRef { get; set; }
        public string? TransactionNo { get; set; }
        public string? CaseState { get; set; }
        public string? CaseReason { get; set; }
        public string? Evidence { get; set; }

        public DateTime OrderDate { get; set; } = DateTime.Now;

        [Required]
        [Column(TypeName = "decimal(18, 2)")]
        public decimal TotalPrice { get; set; }

        [Required]
        [MaxLength(255)]
        public string ShippingAddress { get; set; } = string.Empty;

        [Required]
        [MaxLength(20)]
        public string Phone { get; set; } = string.Empty;

        [Required]
        [MaxLength(50)]
        public string Status { get; set; } = "Pending";

        [MaxLength(500)]
        public string? Note { get; set; }
        public virtual ICollection<OrderDetail> OrderDetails { get; set; } = new List<OrderDetail>();
    }
}