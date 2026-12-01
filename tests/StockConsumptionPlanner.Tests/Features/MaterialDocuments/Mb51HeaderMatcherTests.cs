using StockConsumptionPlanner.App.Features.MaterialDocuments.Shared;

namespace StockConsumptionPlanner.Tests.Features.MaterialDocuments;

public sealed class Mb51HeaderMatcherTests
{
    public static TheoryData<string, Mb51Field> UkrainianHeaders()
    {
        TheoryData<string, Mb51Field> data = new();
        foreach (Mb51FieldMetadata metadata in Mb51FieldCatalog.All)
        {
            data.Add(metadata.UkrainianHeader, metadata.Field);
        }

        return data;
    }

    [Fact]
    public void Catalog_HasAll37FieldsInSpecOrder_AndElevenRequired()
    {
        Assert.Equal(37, Mb51FieldCatalog.All.Count);
        Assert.Equal(
            Enum.GetValues<Mb51Field>(),
            Mb51FieldCatalog.All.Select(metadata => metadata.Field));
        Assert.Equal(
            [
                Mb51Field.EntryDate,
                Mb51Field.EntryTime,
                Mb51Field.PostingDate,
                Mb51Field.DocumentDate,
                Mb51Field.MaterialDocument,
                Mb51Field.MaterialDocumentItem,
                Mb51Field.MaterialDocumentYear,
                Mb51Field.Material,
                Mb51Field.MovementType,
                Mb51Field.Quantity,
                Mb51Field.BaseUnitOfMeasure
            ],
            Mb51FieldCatalog.Required.Select(metadata => metadata.Field));
    }

    [Theory]
    [MemberData(nameof(UkrainianHeaders))]
    public void TryMatch_EveryUkrainianHeader_MapsToItsField(string header, Mb51Field expected)
    {
        Assert.True(Mb51HeaderMatcher.TryMatch(header, out Mb51Field field));
        Assert.Equal(expected, field);
    }

    [Theory]
    [InlineData("Позиція", Mb51Field.PurchaseOrderItem)]
    [InlineData("Позиція у док.мат.", Mb51Field.MaterialDocumentItem)]
    [InlineData("Позиція заявки", Mb51Field.PurchaseRequisitionItem)]
    [InlineData("Номер позиції", Mb51Field.ReservationItem)]
    [InlineData("Поз Контракта", Mb51Field.ContractItem)]
    [InlineData("Замовлення", Mb51Field.OrderNumber)]
    [InlineData("Замовлення на купів.", Mb51Field.PurchaseOrder)]
    public void TryMatch_SimilarItemHeaders_AreNotConfused(string header, Mb51Field expected)
    {
        Assert.True(Mb51HeaderMatcher.TryMatch(header, out Mb51Field field));
        Assert.Equal(expected, field);
    }

    [Theory]
    [InlineData("Елемент іерарх.стр.робіт")]
    [InlineData("Елемент ієрарх.стр.робіт")]
    [InlineData("WBS Element")]
    [InlineData("PS_POSID")]
    public void TryMatch_BothWbsSpellingsAndAliases_MapToWbsElement(string header)
    {
        Assert.True(Mb51HeaderMatcher.TryMatch(header, out Mb51Field field));
        Assert.Equal(Mb51Field.WbsElement, field);
    }

    [Theory]
    [InlineData("  дата   ПРОВОДКИ ", Mb51Field.PostingDate)]
    [InlineData("posting date", Mb51Field.PostingDate)]
    [InlineData("BUDAT", Mb51Field.PostingDate)]
    [InlineData("Quantity", Mb51Field.Quantity)]
    public void TryMatch_IgnoresCaseAndRepeatedWhitespace(string header, Mb51Field expected)
    {
        Assert.True(Mb51HeaderMatcher.TryMatch(header, out Mb51Field field));
        Assert.Equal(expected, field);
    }

    [Theory]
    [InlineData("Позиці")]
    [InlineData("Позиція у док.")]
    [InlineData("Дата")]
    [InlineData("Кількість, шт")]
    [InlineData("")]
    [InlineData(null)]
    public void TryMatch_NeverMatchesByPrefixOrFuzzily(string? header)
    {
        Assert.False(Mb51HeaderMatcher.TryMatch(header, out _));
    }

    [Fact]
    public void SuggestMapping_FirstMatchingColumnWins_AndUnknownColumnsStayUnmapped()
    {
        (int, string)[] columns =
        [
            (1, "Документ матеріалу"),
            (2, "Невідомий стовпець"),
            (3, "Позиція"),
            (4, "Material Document")
        ];

        Dictionary<Mb51Field, int> mapping = Mb51HeaderMatcher.SuggestMapping(columns);

        Assert.Equal(2, mapping.Count);
        Assert.Equal(1, mapping[Mb51Field.MaterialDocument]);
        Assert.Equal(3, mapping[Mb51Field.PurchaseOrderItem]);
    }
}
