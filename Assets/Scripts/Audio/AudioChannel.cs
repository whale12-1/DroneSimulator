/// <summary>
/// Логические шины звука.
///
/// Enum, а не сериализованная ссылка на AudioMixerGroup: после пересборки микшера
/// (Editor/AudioMixerBuilder) внутренние fileID групп меняются, и прямые ссылки
/// в префабах/ассетах теряются (именно так «отухли» моторы ReconDrone и огонь Vefects).
/// Группа по имени находится всегда — см. AudioBus.Get().
/// </summary>
public enum AudioChannel
{
    Master,
    Sfx,
    Drones,
    Vehicles,
    Explosions,
    Ambience,
    UI,
    Radio,
    Voice,
    Music,
    EW
}
