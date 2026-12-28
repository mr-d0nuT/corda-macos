using System;
using System.Collections.Generic;

namespace CuerdaWin
{
    /// <summary>Qué cuelga y en qué orden. No sabe nada de ventanas ni de animaciones.</summary>
    internal sealed class Clothesline
    {
        public const int LooseLimit = 12;
        private const int UndoLimit = 30;

        private readonly List<Garment> _garments = new List<Garment>();   // la más nueva primero
        private readonly List<Action> _undo = new List<Action>();

        public event Action Changed;

        public Garment Newest => _garments.Count > 0 ? _garments[0] : null;
        public List<Garment> Loose => _garments.FindAll(g => !g.Pinned);
        public List<Garment> Pinned => _garments.FindAll(g => g.Pinned);

        /// <summary>De izquierda a derecha: primero lo fijado y después lo demás.</summary>
        public List<Garment> InOrder(string query)
        {
            List<Garment> order = _garments.FindAll(g => g.Pinned && g.Matches(query));
            order.AddRange(_garments.FindAll(g => !g.Pinned && g.Matches(query)));
            return order;
        }

        public Garment FindPicture(string fingerprint)
        {
            return string.IsNullOrEmpty(fingerprint) ? null : _garments.Find(g => g.Fingerprint == fingerprint);
        }

        /// <summary>Con la cuerda llena, la suelta más antigua: la próxima en dejar sitio. Si no, null.</summary>
        public Garment NextToLeave
        {
            get
            {
                List<Garment> loose = Loose;
                return loose.Count >= LooseLimit ? loose[loose.Count - 1] : null;
            }
        }

        public void Hang(Garment garment)
        {
            Garment leaving = NextToLeave;
            if (leaving != null) _garments.Remove(leaving);
            _garments.Insert(0, garment);
            Changed?.Invoke();
        }

        public void Restore(IEnumerable<Garment> garments)
        {
            _garments.AddRange(garments);
            Changed?.Invoke();
        }

        /// <summary>Descuelga varias a la vez; un solo deshacer las devuelve todas a su sitio.</summary>
        public bool TakeDown(ICollection<Garment> garments)
        {
            List<Garment> before = new List<Garment>(_garments);
            if (_garments.RemoveAll(garments.Contains) == 0) return false;
            Remember(() =>
            {
                foreach (Garment g in garments)
                {
                    int place = before.IndexOf(g);
                    if (place < 0 || _garments.Contains(g)) continue;
                    // Detrás de la vecina más cercana que siga colgada.
                    int at = _garments.Count;
                    for (int next = place + 1; next < before.Count; next++)
                    {
                        int index = _garments.IndexOf(before[next]);
                        if (index >= 0) { at = index; break; }
                    }
                    _garments.Insert(at, g);
                }
            });
            Changed?.Invoke();
            return true;
        }

        public void TogglePin(Garment garment)
        {
            garment.Pinned = !garment.Pinned;
            Remember(() => garment.Pinned = !garment.Pinned);
            Changed?.Invoke();
        }

        /// <summary>El contenido de una prenda ha cambiado sin moverse de sitio.</summary>
        public void NotifyEdited() => Changed?.Invoke();

        public bool Undo()
        {
            if (_undo.Count == 0) return false;
            Action last = _undo[_undo.Count - 1];
            _undo.RemoveAt(_undo.Count - 1);
            last();
            Changed?.Invoke();
            return true;
        }

        private void Remember(Action revert)
        {
            _undo.Add(revert);
            if (_undo.Count > UndoLimit) _undo.RemoveAt(0);
        }
    }
}
