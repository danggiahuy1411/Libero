namespace Libero.API.Data;

public class Receipt
{
    public int Id { get; set; }
    public int SupplierId { get; set; }
    public required string SupplierName { get; set; }
    public required string Number { get; set; }
    public int StaffId { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public decimal Total { get; set; }
    public required string Details { get; set; }
}

public class AuditEntry
{
    public long Id { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public int ActorId { get; set; }
    public required string Role { get; set; }
    public required string Action { get; set; }
    public int Status { get; set; }
}
