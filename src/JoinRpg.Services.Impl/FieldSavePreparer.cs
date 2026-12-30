using JoinRpg.DomainTypes.Characters;

namespace JoinRpg.Services.Impl;

/// <summary>
/// Что нужно сделать до сохранения значений полей, снаружи <c>ICharacterPropsService</c>. Само сохранение
/// (<c>FieldSaveHelper</c>) синхронное и репозиториев не видит (ADR017 §7).
/// </summary>
internal class FieldSavePreparer(UserFieldValidator userFieldValidator, IFieldSetupService fieldSetupService)
{
    /// <summary>
    /// Проверяет, что упомянутые пользователи существуют, и отмечает заполненные поля и варианты использованными.
    /// </summary>
    /// <exception cref="FieldUserNotFoundException">Пользователь не найден.</exception>
    public async Task PrepareToSave(FieldLayerContainer fieldsToSet)
    {
        await userFieldValidator.ValidateUserFields(fieldsToSet);
        await fieldSetupService.MarkFieldsUsedIfNotUsedYet(fieldsToSet);
    }
}
