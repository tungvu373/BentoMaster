using System;
using System.Collections.Concurrent;
using UnityEngine;

namespace Bento.Runtime.Bootstrap
{
    public sealed class MainThreadDispatcher : MonoBehaviour
    {
        private readonly ConcurrentQueue<Action> _queue = new ConcurrentQueue<Action>();

        public void Enqueue(Action action)
        {
            if (action != null) _queue.Enqueue(action);
        }

        private void Update()
        {
            int guard = 64;
            while (guard-- > 0 && _queue.TryDequeue(out var action))
            {
                try
                {
                    action();
                }
                catch (Exception ex)
                {
                    Debug.LogException(ex);
                }
            }
        }
    }
}
