using System;
using System.Collections.Generic;

namespace CcmWeb.Models.Entities;

public partial class Bank
{
    public string BankBin { get; set; } = null!;

    public string BankName { get; set; } = null!;

    public string ShortName { get; set; } = null!;

    public bool IsActive { get; set; }

    public virtual ICollection<CompanyBankAccount> CompanyBankAccounts { get; set; } = new List<CompanyBankAccount>();
}
