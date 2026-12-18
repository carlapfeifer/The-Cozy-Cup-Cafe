using Capstone.Core.Models;

namespace Capstone.Core.Reflection;

public sealed class ModelChecks
{
    [Check]
    public void Drink_keeps_its_size_and_price()
    {
        var coffee = new Category("cof", "Coffee", 11);
        var latte = new Drink("cof-chk-1", "Latte", coffee, new Money(14.50m, "RON"), Size.Large);

        if (latte.Size != Size.Large)
            throw new InvalidOperationException($"Expected Large, got {latte.Size}.");

        if (latte.Price.Amount != 14.50m || latte.Price.Currency != "RON")
            throw new InvalidOperationException($"Unexpected price: {latte.Price}.");
    }

    [Check]
    public void Order_stores_added_lines()
    {
        var coffee = new Category("cof", "Coffee", 11);
        var espresso = new Drink("cof-chk-2", "Espresso", coffee, new Money(9.25m, "RON"), Size.Small);
        var order = new Order("RON");

        order.Add(espresso, 2);

        if (order.Lines.Count != 1 || order.Lines[0].Quantity != 2)
            throw new InvalidOperationException("Order did not record the expected line and quantity.");
    }

    [Check]
    public void Describe_returns_labelled_rows_for_menu_item()
    {
        var coffee = new Category("cof", "Coffee", 11);
        var mocha = new Drink("cof-chk-3", "Mocha", coffee, new Money(16.49m, "RON"), Size.Medium);

        var rows = ItemDescriber.Describe(mocha);

        if (rows.Count < 2)
            throw new InvalidOperationException($"Expected at least 2 detail rows, got {rows.Count}.");

        if (rows[0].Label != "Name" || rows[0].Value != "Mocha")
            throw new InvalidOperationException($"Unexpected first row: {rows[0].Label} = {rows[0].Value}");
    }
}