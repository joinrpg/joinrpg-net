using System.Text.Json;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace JoinRpg.Portal.Infrastructure.XApi;

/// <summary>
/// Значения полей персонажа приходят словарём «id поля → произвольный JSON», и генератор описывает его как
/// безликий <c>object</c>. Дописываем, какие значения допустимы и что они значат для каждого типа поля (#6517).
/// </summary>
public sealed class FieldValuesSchemaTransformer : IOpenApiSchemaTransformer
{
    public const string Rules = """
        Ключ — id поля (`projectFieldId` из `metadata/fields`), значение зависит от типа поля (`fieldType`):

        - `String`, `Text`, `Uri`, `Login`, `PinCode` — строка;
        - `Number` — число;
        - `Checkbox` — `true` или `false`, на другое значение ответ 400;
        - `Dropdown` — id варианта (`projectFieldVariantId`);
        - `MultiSelect`, `ScheduleRoomField`, `ScheduleTimeSlotField` — массив id вариантов или строка с id через запятую;
        - `UserLink` — id пользователя;
        - `MultiUserLink`, `ScheduleAuthorField` — массив id пользователей или строка с id через запятую;
        - `Header` — это заголовок, значения у него не бывает.

        `null` или пустая строка очищают поле. Обязательное поле очистить нельзя (ответ 400), кроме чекбокса: его
        они выключают. Поля, которых в запросе нет, не меняются. Пустые пин-код, имя персонажа и ведущего мероприятия
        (если заявка утверждена) сайт при сохранении заполняет сам.

        Поле заявки (`boundTo` = `Claim`) можно заполнить, только когда на персонажа принята заявка, иначе ответ 400.
        При создании персонажа заявки ещё нет.
        """;

    public Task TransformAsync(OpenApiSchema schema, OpenApiSchemaTransformerContext context, CancellationToken cancellationToken)
    {
        if (context.JsonTypeInfo.Type == typeof(Dictionary<int, JsonElement>))
        {
            Describe(schema);
        }
        return Task.CompletedTask;
    }

    public static void Describe(OpenApiSchema schema)
    {
        schema.Type = JsonSchemaType.Object;
        schema.Description = Rules;
        schema.AdditionalProperties = new OpenApiSchema
        {
            AnyOf =
            [
                new OpenApiSchema { Type = JsonSchemaType.String },
                new OpenApiSchema { Type = JsonSchemaType.Number },
                new OpenApiSchema { Type = JsonSchemaType.Boolean },
                new OpenApiSchema { Type = JsonSchemaType.Array, Items = new OpenApiSchema { Type = JsonSchemaType.Integer } },
                new OpenApiSchema { Type = JsonSchemaType.Null },
            ],
        };
    }
}
