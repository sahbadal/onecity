using System;
using System.Collections.Generic;
using UnityEngine;

namespace OneCity.Npc
{
    internal enum Detail
    {
        Hidden,
        Low,
        Full
    }

    /// <summary>Decides who is drawn and how well. The nearest people come first.</summary>
    internal sealed class DetailPicker
    {
        private float[] _distances = new float[64];
        private int[] _order = new int[64];

        /// <param name="share">How much of the limits to use, from 0 to 1.</param>
        /// <param name="details">In: what everybody has now. Out: what everybody should get.</param>
        public void Pick(PedestrianSimulation people, Vector3 viewer, CrowdDrawing drawing, float share, List<Detail> details)
        {
            float visibleDistance = drawing.VisibleDistance * share;
            float fullDistance = drawing.FullDetailDistance * share;
            int maxVisible = Mathf.RoundToInt(drawing.MaxVisible * share);
            int maxFull = Mathf.RoundToInt(drawing.MaxFullDetail * share);
            int candidates = 0;
            if (_order.Length < people.Count)
            {
                _distances = new float[people.Count * 2];
                _order = new int[people.Count * 2];
            }

            for (int i = 0; i < people.Count; i++)
            {
                ref readonly Pedestrian person = ref people[i];
                float distance = Vector3.Distance(person.Position, viewer) * GetLoyalty(details[i]);
                details[i] = Detail.Hidden;
                if (person.IsInside || distance > visibleDistance)
                    continue;
                _distances[candidates] = distance;
                _order[candidates++] = i;
            }

            Array.Sort(_distances, _order, 0, candidates);
            for (int rank = 0; rank < candidates && rank < maxVisible; rank++)
            {
                bool isFull = rank < maxFull && _distances[rank] <= fullDistance;
                details[_order[rank]] = isFull ? Detail.Full : Detail.Low;
            }
        }

        // Whoever has a level already keeps it a little longer, so nobody flickers at the border.
        private static float GetLoyalty(Detail detail) =>
            detail == Detail.Full ? 0.9f : detail == Detail.Low ? 0.95f : 1f;
    }
}
