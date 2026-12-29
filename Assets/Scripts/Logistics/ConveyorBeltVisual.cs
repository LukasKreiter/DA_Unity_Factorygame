using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public class ConveyorBeltVisual : MonoBehaviour
{
    private ConveyorBelt belt;

    [SerializeField] private GameObject itemPrefab;
    [SerializeField] private float itemHeight = 0.25f;

    private Dictionary<BeltItem, Transform> cubes = new Dictionary<BeltItem, Transform>();
    private List<BeltItem> toDelete = new List<BeltItem>();

    private void Awake()
    {
        belt = GetComponent<ConveyorBelt>();
    }
    private void Update()
    {
        foreach (BeltItem item in belt.Items) {
            if (!cubes.ContainsKey(item))
            {
                Transform cube = Instantiate(itemPrefab, transform).transform;
                Material material = item.item.Material;
                if (material != null)
                    cube.GetComponent<Renderer>().sharedMaterial = material;
                cubes.Add(item, cube);
            }
            Vector3 point = belt.Path.GetPoint(item.position);
            Quaternion rotation = Quaternion.LookRotation(belt.Path.GetDirection(item.position));
            cubes[item].SetPositionAndRotation(point + Vector3.up * itemHeight, rotation);
        }

        foreach (KeyValuePair<BeltItem, Transform> entry in cubes)
        {
            if (!belt.Items.Contains(entry.Key))
            {
                toDelete.Add(entry.Key);
            }
        }

        foreach (BeltItem item in toDelete) {
            Destroy(cubes[item].gameObject);
            cubes.Remove(item);
        }
        toDelete.Clear();
    }
}
