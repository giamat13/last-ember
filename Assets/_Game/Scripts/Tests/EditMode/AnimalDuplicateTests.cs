using System.Collections.Generic;
using LastEmber.AI;
using LastEmber.Core;
using NUnit.Framework;
using UnityEngine;

namespace LastEmber.Tests
{
    public class AnimalDuplicateTests
    {
        [Test]
        public void CopiesOfOneAnimalLoadOnce()
        {
            var animals = new List<AnimalSave>();
            for (int i = 0; i < 100; i++)
            {
                animals.Add(new AnimalSave { kind = "wolf_pup", birthHour = 30, position = Vector3.one * i });
                animals.Add(new AnimalSave { kind = "hare", position = Vector3.one });
            }
            animals.Add(new AnimalSave { kind = "hare", position = Vector3.zero });
            Assert.AreEqual(3, AnimalSpawner.Unique(animals).Count);
        }
    }
}
