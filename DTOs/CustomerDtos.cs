using System.ComponentModel.DataAnnotations;
using AcxiomCRM.Models;
using AcxiomCRM.Validation;
using AcxiomCRM.ViewModels;

namespace AcxiomCRM.DTOs;

public record CustomerDto(
    int CustomerId, string CustomerCode, string CustomerName, string Email, string Phone, string? CompanyName,
    string? Address, string? City, string? State, CustomerStatus Status, string AssignedToId, string? AssignedToName,
    string? Notes, DateTime CreatedDate, DateTime? ModifiedDate)
{
    public static CustomerDto From(Customer c) => new(
        c.CustomerId, c.CustomerCode, c.CustomerName, c.Email, c.Phone, c.CompanyName, c.Address, c.City, c.State,
        c.Status, c.AssignedTo, c.AssignedUser?.FullName, c.Notes, c.CreatedDate, c.ModifiedDate);
}

public class CustomerRequest
{
    [Required(ErrorMessage = "Customer Name is required.")]
    [StringLength(100, ErrorMessage = "Customer Name cannot exceed 100 characters.")]
    public string CustomerName { get; set; } = "";

    [Required(ErrorMessage = "Email is required.")]
    [EmailAddress(ErrorMessage = "Enter a valid email address.")]
    [StringLength(150)]
    public string Email { get; set; } = "";

    [Required(ErrorMessage = "Phone is required.")]
    [IndianPhone]
    public string Phone { get; set; } = "";

    [StringLength(150)] public string? CompanyName { get; set; }
    [StringLength(250)] public string? Address { get; set; }
    [StringLength(60)] public string? City { get; set; }
    [StringLength(60)] public string? State { get; set; }
    public CustomerStatus Status { get; set; } = CustomerStatus.Active;
    public string? AssignedTo { get; set; }
    [StringLength(1000)] public string? Notes { get; set; }

    public CustomerFormViewModel ToForm(int id = 0) => new()
    {
        CustomerId = id, CustomerName = CustomerName, Email = Email, Phone = Phone, CompanyName = CompanyName,
        Address = Address, City = City, State = State, Status = Status, AssignedTo = AssignedTo, Notes = Notes
    };
}

public record MessageDto(string Message);
