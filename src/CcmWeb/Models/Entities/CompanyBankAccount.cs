using System;
using System.Collections.Generic;

namespace CcmWeb.Models.Entities;

public partial class CompanyBankAccount
{
    public int AccountId { get; set; }

    public string BankBin { get; set; } = null!;

    public string AccountNumber { get; set; } = null!;

    public string AccountHolder { get; set; } = null!;

    public bool IsDefault { get; set; }

    public bool IsActive { get; set; }

    public virtual Bank BankBinNavigation { get; set; } = null!;
}
