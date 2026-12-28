using Area11.Core.Models;

namespace Area11.Core.Services;

/// <summary>One description for hover and deep-dive. Existing database module keys are unchanged.</summary>
public static class PermissionDocumentation
{
    // Braces are deliberate: the pattern combinators and || read differently to a person than to the
    // compiler, and this file is read by whoever audits a permission next.
    public static bool IsSensitive(string module)
    {
        return module is Modules.Profit or Modules.PurchaseCost or Modules.Suppliers or Modules.Customers
            or Modules.SalesSupervisor or Modules.SalesDisputeRaise or Modules.SalesDisputeResolve
            or Modules.SalesVoidRequest or Modules.SalesVoidApproveSame or Modules.SalesVoidApproveLarge
            or Modules.SalesVoidApproveCross or Modules.ReturnsSplit
            || IsOnlineMoney(module);
    }

    /// <summary>
    /// Online-money permissions get their own heading in Settings (owner, point 8: "a separate
    /// tick so a person can see exactly what it allows"). They are sensitive too: each one moves
    /// money, reveals a number or hands over a file.
    /// </summary>
    public static bool IsOnlineMoney(string module) => Array.IndexOf(Modules.OnlineMoney, module) >= 0;

    public static PermissionDefinition For(string module)
    {
        var summary = module switch
        {
            Modules.Profit => "View explicit profit and margin on permitted pages. Does not grant raw purchase cost.",
            Modules.PurchaseCost => "View purchase cost, related totals and stock valuation on migrated permitted pages. Does not grant explicit profit.",
            Modules.Suppliers => "D-114: Supplier account amounts, payments, returns and statements even with Cost/main OFF. Direct item/batch cost needs Cost/main. Paying beyond the payable may create a supplier advance only when the independent supplier-advance switch is on and the excess fits that transaction's cap.",
            Modules.Customers => "Customer accounts, collection receipts, credit history and statements use current Customers access. Explicit profit additionally needs View Profit + main ON.",
            Modules.Pos => "Prepare and make sales. Rate changes, discounts and Extra need separate per-person pricing allowances.",
            Modules.Sales => "Read saved bills and prepare their history/reprints; time correction remains owner-only.",
            Modules.SalesSupervisor => "Separate approval authority for sale corrections; it does not grant another module or Owner powers.",
            Modules.SalesDisputeRaise => "Raise a sale dispute and append notes/evidence. Resolution remains Owner-only.",
            Modules.SalesDisputeResolve => "Reserved for the Owner's dispute-resolution workflow; other roles cannot resolve a dispute.",
            Modules.SalesVoidRequest => "Request a linked sale void; the applicable Supervisor/Owner approval path still applies.",
            Modules.SalesVoidApproveSame => "Approve a same-shift void under Rs 10,000 as a separately designated Supervisor.",
            Modules.SalesVoidApproveLarge => "Approve the Supervisor half of a same-shift void of Rs 10,000 or more; Owner approval is also required.",
            Modules.SalesVoidApproveCross => "Approve the Supervisor request half for an old-shift/legacy sale; Owner approval is also required.",
            Modules.Returns => "Use customer returns and provisional returns; stock and refundable limits still apply.",
            Modules.ReturnsSplit => "Owner-ticked authority to choose an explicit customer-return split. Cash, Online and Goods remain manual parts; Credit/Advance remains owner-only in this stage.",
            Modules.Products => "Search the catalog and product history. Does not by itself grant purchase cost or product editing rights.",
            Modules.Purchases => "Receive deliveries and prepare purchase documents. Create and purchase draft open/save/post require current Purchases plus View Purchase Cost and the main switch; summary list/discard need current Purchases only.",
            Modules.Stock => "Stock write-off/count-correction workflows; actual batch stock rules remain mandatory.",
            Modules.StockTake => "Stock-count sessions and sheets; frozen monetary outputs need independent cost/main visibility. Applying a count has additional owner checks.",
            Modules.LocationManage => "Assign or transfer stock between physical audit locations. Row/column naming and cabinet layout remain owner-only.",
            Modules.Reorder => "Reorder quantities, suppliers and order messages. Last purchase cost needs the separate cost grant.",
            Modules.Cash => "Cash/shift and expense workflows. Goods-cost preparation/history/totals/results/vouchers have independent cost/main visibility; ordinary cash amounts retain Cash access.",
            Modules.Reports => "Read reports. Reports access alone does not grant explicit profit or migrated purchase-cost fields.",
            Modules.Audit => "Black box menu visibility requires current Audit + View Purchase Cost + View Profit + main ON (D-115). Existing metadata/detail behavior is unchanged; CSV also requires the dedicated bulk-file permission.",
            Modules.Import => "Allow Excel/CSV Bulk Export & Import: owner by default; managers/staff require an explicit owner grant. Product cost files need Cost/main; mixed shop workbook needs both financial grants/main. No masked-zero editable file.",
            Modules.Backup => "Backup/restore workflows involving the whole shop dataset, including financial history and photos.",
            Modules.Settings => "Edit ordinary settings. Owner-only identity, financial main switch and secret controls keep their extra guards.",
            Modules.Staff => "Staff administration remains owner-only. Giving this module to a manager does not make them an owner.",
            Modules.Sync => "Cloud synchronization can transfer the whole shop dataset; it is not a filtered financial report.",
            Modules.CloseApp => "May close the protected application through its authorized close flow; does not grant other modules.",
            Modules.AlertsDismiss => "End an alert on the Alerts page by writing a reason (the owner alone may end an alert without this tick). Ending a reminder from the bell needs no grant; ending a serious alert does. Price, stock and cash alerts are all covered by this one permission - there is no second door.",
            Modules.PaymentsReconcile => "Settle a difference between the expected online/cash money and what was really counted, by picking 'counting mistake' or 'real difference' and writing the reason. A counting mistake changes no balance and has no amount limit; a real difference changes the balance only up to the limit in Settings (500 by default). The owner always may, without a tick and without a limit. Every settlement is written into the black box with who, when, how much, why and what was done. This does not grant the black box itself.",
            Modules.PaymentsReveal => "Show a whole account or mobile number outside the black box (the normal screen shows ***12345). Use and reason are logged. The owner always may. This does not grant the black box, does not grant editing a saved number, and does not remove the masked display for anybody else.",
            Modules.AuditExport => "Download the black box as a file with a date range (1/7/30 days, 6 months, lifetime, or from-to). Every download is itself written into the black box: who, when, which range, how many lines. The owner always may, without the bulk-file grant; anybody else needs this tick and the bulk-file permission. Downloading never edits, deletes or hides a line.",
            Modules.CustomersCreditLimit => "Raise or lower any customer's credit limit - the amount the shop is willing to leave unpaid. Without this tick the limit can be read but not changed. The owner always may. This does not grant sending money or changing a balance. A customer limit of zero is a hard zero ceiling on new credit for every role; no setting or role bypasses it. Every change is written into the black box with the old and the new amount.",
            _ => throw new ValidationException("Choose an existing permission.")
        };
        var scope = module switch
        {
            Modules.Profit => "Explicit Dashboard, report, doctor/customer and Product History profit follows the common main switch and this grant. Catalog margin is calculated before raw cost is masked. Item-price quotes return a separate ProfitKnown projection. This is not a pricing/discount allowance and does not grant purchase-cost fields.",
            Modules.PurchaseCost => "Migrated paths: catalog cost; Product History purchase rate AND line total AND Bought aggregate (including new CSV/document preparation); Reorder last cost; Dead Stock valuation; ReportTotals sale/restock cost and purchases aggregate; item-price quote cost; purchase invoice line/Total/Paid/Due amounts; expired supplier batch cost and valuation; generic batch read cost/valuation for Stock, Cash/expense and Suppliers. Raw batch-cost previews require Cost/main. D-114 SupplierReturn uses fresh quantity/pack preparation with an explicit unknown-cost flag when direct cost is hidden. Stock write-off history/today/result and stock-take current/history/frozen sheet/found-product/document/Open/Apply outputs now project cost separately; private frozen valuation stays unchanged. Expense goods-drawing list/today/result/voucher amounts now use the same independent cost/main gate, without hiding ordinary module-authorized cash expense or cash drawing amounts. Purchase Create and draft open/save/post now recheck current Purchases + Cost/main before raw payload/write; summary list/discard remain current module-only. Unsaved form money is masked and saves blocked on next check, not erased or replaced by editable zero. Editable product CSV/XLSX is now all-or-refuse with the bulk grant plus Cost/main; mixed shop workbook and raw audit detail require both financial grants/main. Receiving/write-off/expense raw-cost preparation refuses missing cost access; SupplierReturn allows quantity-only preparation, never a masked zero treated as known. D-114 Supplier accounting totals/settlements remain visible without this grant or main ON, so purchase cost can be inferred.",
            Modules.Suppliers => "D-114 ACCOUNTING EXCEPTION B: current Suppliers module access allows purchases/paid/payable, movements, statements/bulk statements, profile sharing, Pay and SR settlement amounts even when Cost/main is OFF. For example paid500 + payable1500 can reveal purchase2000; the owner explicitly accepts this inference, including SR total/quantity. Direct product/batch cost and tray previews still require independent View Purchase Cost + main ON. Manual/expired SR preparation re-reads current IDs/quantity/pack; hidden costs have CostKnown=false, not a known zero. Pay/Return recheck current active same-role account and Supplier module inside the transaction; server-side costs, stock rules and accounting remain authoritative.",
            Modules.Customers => "Customer list/account, receipt, monthly/bulk statements and history use the Customers module. Explicit customer profit also needs View Profit and the main switch. Account balances and credit limits are separate financial workflows, not a purchase-cost grant. Collection rechecks the current active Customers actor inside its transaction; an excess may become an advance only when the independent customer-advance switch is on and the excess fits that transaction's cap. A collection against an already-negative customer balance is refused. Doctors and lifetime customer profit require current Customers, with Profit/main separately enforced; company reps use current Products. Profile sharing rebuilds the current account; active-view checks clear stale selections/receipts or mask profit.",
            Modules.ReturnsSplit => "Applies only to the explicit split route on the customer Returns screen and its quote/save transaction. The owner always may; another person needs both current Returns access and this owner-ticked grant. Cash, Online and Goods can be chosen manually. Credit/Advance is not granted by this tick and remains owner-only in this stage. Existing direct return routes, credit-limit rules, receipts and history wording are not expanded by this permission.",
            Modules.PaymentsReconcile => "Covers settling the money difference on BOTH halves separately: the cash (drawer) difference and the online (wallet) difference each have their own limit in Settings, both 500 by default. A counting mistake is a written note in `shift_notes` and moves nothing at all; a real difference writes a `shift_discrepancies` row whose `kind='real'` and whose amount is the difference itself - the balance follows that row, never the other way round. Nothing here edits a past bill, a past shift or a printed slip; the settle row is a new witness line, and the black box keeps both the old and the new value. The settle is refused, with the reason on screen, when the account is not active, the tick is missing, the amount is over the limit, or the reason is shorter than three letters.",
            Modules.PaymentsReveal => "Applies to the account/mobile numbers stored on an online entry. The reveal is a read: it returns the number to the screen once, it does not unlock a column, and nothing is cached for the next window. Every reveal is written into the black box with the entry it belonged to, the reason and the person. The black box itself shows the whole number without this permission - this tick is what lets the same whole number be seen on an ordinary page. Editing a stored number keeps its own separate rule and its own audit line.",
            Modules.AuditExport => "The file is built first, then the download line is written after the file exists, so the file never contains its own download row and a later download does contain it (owner, point 10). The line records the person, the moment, the range that was chosen and how many lines left the building. A download NEVER edits, hides or deletes an audit line, and the black box has no masking at all - the whole phone and account number are in the file. The range filters change what is included, never what a line says. A failed build writes nothing and says why on screen.",
            Modules.CustomersCreditLimit => "Covers the credit limit only - not the balance or a credit bill. Zero is a hard zero ceiling on new credit, not 'no limit'; the limit check still applies to every role. The change is written into the black box with the customer, the old amount and the new amount, because a raised limit is the shop promising to leave more money unpaid. Reading a limit needs the ordinary Customers access, not this tick.",
            _ => summary + " Opening a page is not authorization for every action. Existing owner-only, account, transaction and workflow-specific checks still apply."
        };

        // Written as statements rather than nested ?: so a future permission cannot quietly pick the
        // wrong branch by falling through an unreadable chain.
        string prerequisites;
        if (module == Modules.ReturnsSplit)
        {
            prerequisites = "Active account + current Returns access + this owner-ticked return-split permission. The owner always may; manager/salesman rank never hands it out. Credit/Advance remains owner-only in this stage.";
        }
        else if (IsOnlineMoney(module))
        {
            prerequisites = "Active account + this tick. The owner is always allowed without it and can never lock himself out. "
                + "Rank (manager/salesman) never hands this out - it is ticked for one person on purpose.";
        }
        else if (PermissionService.IsFinancialVisibility(module))
        {
            prerequisites = "Main profit/cost switch ON + this person's grant + the relevant page/module. "
                + "Manager rank is not a financial grant. An explicit owner financial denial is respected.";
        }
        else
        {
            prerequisites = "Active account + this module; action-specific permissions and owner-only restrictions still apply. "
                + "Profit/cost visibility grants do not automatically grant this page.";
        }

        var note = IsSensitive(module) || module is Modules.Import or Modules.Backup or Modules.Sync or Modules.Audit
            ? "GLOBAL ROLLOUT OPEN: D-114 Supplier accounting exception is deliberate; other outputs, sessions and stale prepared objects still need review. Authorized profit, cost or balance figures can imply other numbers. Existing files/prints cannot be recalled. No all-route secrecy claim."
            : "Read the action's own rules as well. Windows/runtime and full Phase4 route audit remain pending; this explanation is not a security certification.";

        // Every online-money tick moves money, reveals a number or hands over a file, so it carries
        // the same honest warning as the other money permissions instead of the mild default.
        if (IsOnlineMoney(module))
        {
            note = "Every use is written into the black box and nothing here can be edited, hidden or deleted afterwards. "
                + "This tick does not grant any other permission, does not make the person an owner, and is not handed out by rank.";
        }
        else if (module == Modules.ReturnsSplit)
        {
            note = "The owner can change this per-person tick. A split return is audited with its return; this tick does not grant Credit/Advance, credit-limit changes, or another C3 screen.";
        }

        var title = module switch
        {
            Modules.Suppliers => "Supplier ledger access (Suppliers)",
            Modules.Customers => "Customer ledger access (Customers)",
            _ => Modules.Label(module)
        };
        return new PermissionDefinition(module, title, summary, scope, prerequisites, note);
    }
}
