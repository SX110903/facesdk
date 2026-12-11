namespace Tai.App.ViewModels;

/// <summary>Un documento con una foto que se puede cambiar pegando o arrastrando otra a su ventana.</summary>
internal interface IPhotoHolder
{
    Task UsePhotoAsync(Func<Task<byte[]?>> load);
}
