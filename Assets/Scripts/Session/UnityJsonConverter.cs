using UnityEngine;

namespace Tombala.Session
{
    public sealed class UnityJsonConverter : IJsonConverter
    {
        public string ToJson(object value) => JsonUtility.ToJson(value);
        public T FromJson<T>(string json) => JsonUtility.FromJson<T>(json);
    }
}
