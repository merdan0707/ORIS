namespace Metro2033.Protocol.Attributes;

/// <summary>Помечает поле модели пакета стабильным числовым идентификатором.</summary>
[AttributeUsage(AttributeTargets.Field)]
public class XFieldAttribute : Attribute
{
    public byte FieldId { get; }

    public XFieldAttribute(byte fieldId)
    {
        FieldId = fieldId;
    }
}