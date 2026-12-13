using UnityEngine;

// Тихий эмбиент улицы на фоне игры: петля amb_street под дождём и музыку.
// Создаётся автозапуском на объекте AudioManager; поля можно крутить в инспекторе,
// если объект перенесут в сцену вручную.
public class StreetAmbience : MonoBehaviour
{
    [Tooltip("Какой клип играет фоном. По умолчанию шум улицы.")]
    [SerializeField] private SoundId _sound = SoundId.AmbStreet;

    [Tooltip("Громкость фона: не должна перекрывать шаги и реплики.")]
    [SerializeField, Range(0f, 1f)] private float _volume = 0.18f;

    [Tooltip("Сколько секунд фон входит после старта сцены.")]
    [SerializeField] private float _fadeIn = 2f;

    private void Start()
    {
        if (AudioManager.Instance != null)
        {
            AudioManager.Instance.PlayLoop(_sound, _volume, _fadeIn);
        }
    }
}
