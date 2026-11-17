using System;

// Shared quote calculation for the blacksmith and individual shaman products.
public static class ShopPricing
{
    public static int StageTier(string sceneName)
    {
        if (string.IsNullOrEmpty(sceneName) || !sceneName.StartsWith("Stage", StringComparison.Ordinal))
            return 1;
        int dash = sceneName.IndexOf('-', 5);
        return dash > 5 && int.TryParse(sceneName.Substring(5, dash - 5), out int stage)
            ? Math.Max(1, Math.Min(5, stage)) : 1;
    }

    public static int UnitPrice(int basePrice, int purchasedCount)
    {
        int price = Math.Max(0, basePrice);
        for (int i = 0; i < Math.Max(0, purchasedCount) && price > 0 && price < int.MaxValue; i++)
            price = NextPrice(price);
        return price;
    }

    private static int NextPrice(int price)
    {
        if (price <= 0) return 0;
        // Round half up and keep positive integer prices increasing by at least one.
        long increase = Math.Max(1L, ((long)price + 5L) / 10L);
        return (int)Math.Min(int.MaxValue, price + increase);
    }

    public static long TotalPrice(int basePrice, int purchasedCount, int quantity)
    {
        int price = UnitPrice(basePrice, purchasedCount);
        if (quantity <= 0 || price == 0) return 0;
        long total = 0;
        for (int i = 0; i < quantity; i++)
        {
            total += price;
            // No wallet can afford more than int.MaxValue. Do not wrap or undercharge.
            if (total > int.MaxValue) return (long)int.MaxValue + 1;
            price = NextPrice(price);
        }
        return total;
    }

    public static int AffordableCount(int basePrice, int purchasedCount, int budget, int limit)
    {
        int low = 0;
        int high = Math.Max(0, limit);
        while (low < high)
        {
            int mid = low + (int)(((long)high - low + 1) / 2);
            if (TotalPrice(basePrice, purchasedCount, mid) <= Math.Max(0, budget)) low = mid;
            else high = mid - 1;
        }
        return low;
    }
}
