namespace TouchpadTablet.Input;

/// <summary>Touchpad'den gelen tek bir okuma.</summary>
/// <param name="Touching">Parmak temas ediyor mu?</param>
/// <param name="ContactId">Parmağın kimliği (birden fazla parmağı ayırt etmek için).</param>
/// <param name="RawX">Ham X değeri.</param>
/// <param name="RawY">Ham Y değeri.</param>
/// <param name="X">Touchpad üzerindeki konum, 0-1 arası (soldan sağa).</param>
/// <param name="Y">Touchpad üzerindeki konum, 0-1 arası (yukarıdan aşağıya).</param>
public readonly record struct TouchpadSample(bool Touching, int ContactId, uint RawX, uint RawY, double X, double Y);
