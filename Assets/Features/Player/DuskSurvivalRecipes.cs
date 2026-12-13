using DuskCore.Types;

namespace DuskFeatures.Player
{
    public readonly struct DuskRecipeIngredient
    {
        public ResourceKind Kind { get; }
        public int Amount { get; }

        public DuskRecipeIngredient(ResourceKind kind, int amount)
        {
            Kind = kind;
            Amount = amount;
        }
    }

    public sealed class DuskSurvivalRecipe
    {
        public string Name { get; }
        public DuskRecipeIngredient[] Inputs { get; }
        public ResourceKind Output { get; }
        public int OutputAmount { get; }
        public string MissingResourceMessage { get; }
        public string SuccessMessage { get; }

        public DuskSurvivalRecipe(string name, DuskRecipeIngredient[] inputs, ResourceKind output, int outputAmount,
            string missingResourceMessage, string successMessage)
        {
            Name = name;
            Inputs = inputs ?? new DuskRecipeIngredient[0];
            Output = output;
            OutputAmount = outputAmount;
            MissingResourceMessage = missingResourceMessage;
            SuccessMessage = successMessage;
        }
    }

    /// <summary>Authoritative recipe catalogue. Recipe application itself lives in DuskSurvivalGameplay.</summary>
    public static class DuskSurvivalRecipes
    {
        public static readonly DuskSurvivalRecipe Bandage = new DuskSurvivalRecipe(
            "Bandaj",
            new[]
            {
                new DuskRecipeIngredient(ResourceKind.Herb, 1),
                new DuskRecipeIngredient(ResourceKind.Fiber, 2)
            },
            ResourceKind.Medicine, 1,
            "Bandaj için 1 ot ve 2 lif gerekli.",
            "Bandaj hazırladın.");

        public static readonly DuskSurvivalRecipe WaterFilter = new DuskSurvivalRecipe(
            "Su Filtresi",
            new[]
            {
                new DuskRecipeIngredient(ResourceKind.Wood, 1),
                new DuskRecipeIngredient(ResourceKind.Fiber, 2),
                new DuskRecipeIngredient(ResourceKind.Scrap, 1)
            },
            ResourceKind.Filter, 1,
            "Su filtresi için 1 odun, 2 lif ve 1 hurda gerekli.",
            "Su filtresi hazırladın.");
    }
}
