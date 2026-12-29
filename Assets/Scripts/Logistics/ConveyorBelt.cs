using System.Collections.Generic;
using UnityEngine;

public class ConveyorBelt : MonoBehaviour, IItemReceiver, ITickable
{
    [SerializeField][Min(0.1f)] private float speed = 1f;
    [SerializeField][Min(0.1f)] private float itemSpacing = 0.5f;
    [SerializeField] private OutputPort from;
    [SerializeField] private InputPort to;

    private IItemReceiver target;

    private readonly List<BeltItem> items = new List<BeltItem>();

    public BeltPath Path { get; private set; }
    public IReadOnlyList<BeltItem> Items => items;

    private void Awake()
    {
        if (from != null && to != null)
        {
            Path = new BeltPath(from.transform.position, from.transform.forward,
                                to.transform.position, to.transform.forward);
        }
    }

    private void OnEnable()
    {
        TickManager.Instance.Register(this);
    }

    private void OnDisable()
    {
        if (TickManager.Instance != null)
            TickManager.Instance.Unregister(this);
    }

    private void Start()
    {
        if (Path == null)
        {
            Debug.LogWarning($"{name}: From oder To fehlt, das Band ist nicht verbunden.", this);
            return;
        }

        from.Connect(this);
        Connect(to);
    }

    public void Connect(IItemReceiver receiver)
    {
        target = receiver;
    }

    public bool TryInsert(ItemData item)
    {
        if (items.Count != 0 && items[items.Count - 1].position < itemSpacing)
        {
            return false;
        }
        items.Add(new BeltItem(item));
        return true;
    }

    public void Tick()
    {
        if (Path == null || items.Count == 0)
        {
            return;
        }

        float step = speed * TickManager.Instance.TickDuration;

        for (int i = 0; i < items.Count; i++)
        {
            float maxPosition = i == 0 ? Path.Length : items[i - 1].position - itemSpacing;
            items[i].position = Mathf.Min(items[i].position + step, maxPosition);
        }

        if (target != null && items[0].position >= Path.Length && target.TryInsert(items[0].item))
        {
            items.RemoveAt(0);
        }
    }
}